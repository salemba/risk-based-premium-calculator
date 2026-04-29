using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using RiskPremiumCalculator.API.Models;

namespace RiskPremiumCalculator.API.Services
{
    // TODO: This class has grown too large — split into smaller services (backlog #47)
    // WARNING: Do not modify the static cache without locking — concurrency risk (see incident #23)
    /// <summary>
    /// Core premium calculation engine.
    /// Also handles: quote persistence, email notifications, audit logging, report generation.
    /// WARNING: Uses double/float arithmetic — known rounding artefacts in edge cases.
    /// TODO: Replace magic numbers with config-driven rate tables (tracked in backlog #12).
    /// </summary>
    public class PremiumCalculationService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<PremiumCalculationService> _logger;
        private readonly EmailNotificationService _emailService;   // stub — never fully implemented
        private readonly AuditLogService _auditService;            // stub — bypassed by WriteAuditLog()
        private readonly QuoteRepository _quoteRepository;        // stub — bypassed by SaveQuoteToDatabase()

        // Static in-memory cache — no expiry policy, no thread safety, never cleared in production
        private static readonly Dictionary<string, QuoteResponse> _quoteCache =
            new Dictionary<string, QuoteResponse>();
        private static int _totalQuotesGenerated = 0;

        // Hardcoded paths — will break in any environment other than the original dev machine
        private const string RATE_CONFIG_PATH = @"C:\InsuranceApp\config\rates.json";
        private const string AUDIT_LOG_PATH   = @"C:\InsuranceApp\logs\audit.log";
        private const string REPORT_DIR       = @"C:\InsuranceApp\reports\";

        public PremiumCalculationService(
            IConfiguration configuration,
            ILogger<PremiumCalculationService> logger,
            EmailNotificationService emailService,
            AuditLogService auditService,
            QuoteRepository quoteRepository)
        {
            _configuration  = configuration;
            _logger         = logger;
            _emailService   = emailService;
            _auditService   = auditService;
            _quoteRepository = quoteRepository;
        }

        public QuoteResponse Calculate(QuoteRequest request)
        {
            // ----------------------------------------------------------------
            // CACHE CHECK — key built by string concatenation (no separator)
            // "Age=28, London, 180" and "Age=281, ondon, 80" produce the same key
            // ----------------------------------------------------------------
            string cacheKey = request.Age + "_" + request.Location + "_" + request.VehiclePowerBhp;
            if (_quoteCache.ContainsKey(cacheKey))
            {
                WriteAuditLog("CACHE_HIT", cacheKey);
                return _quoteCache[cacheKey];
            }

            // ----------------------------------------------------------------
            // INPUT VALIDATION — duplicated from DataAnnotations on QuoteRequest,
            // but with different bounds (17 vs 18) — inconsistency with model
            // ----------------------------------------------------------------
            if (request.Age < 17 || request.Age > 99)
            {
                WriteAuditLog("VALIDATION_FAIL", "Age out of range: " + request.Age);
                throw new Exception("Age must be between 17 and 99");   // generic Exception, leaks to client
            }
            if (string.IsNullOrEmpty(request.Location))
                throw new Exception("Location is required");
            if (request.VehiclePowerBhp <= 0)
                throw new Exception("Vehicle power must be positive");

            // ----------------------------------------------------------------
            // RATE CONFIG — reads from hardcoded file path, swallows FileNotFoundException
            // Falls back silently to magic numbers below; ops team never alerted
            // ----------------------------------------------------------------
            RateConfig rateConfig = null;
            try
            {
                string json = File.ReadAllText(RATE_CONFIG_PATH);
                rateConfig = JsonConvert.DeserializeObject<RateConfig>(json);
            }
            catch (Exception ex)
            {
                // TODO: alert ops when config file is missing (backlog #61)
                _logger.LogWarning("Rate config not found, falling back to defaults: " + ex.Message);
            }

            // ----------------------------------------------------------------
            // BASE PREMIUM — magic number; rateConfig loaded above but never used
            // ----------------------------------------------------------------
            double basePremium = 450.00;

            // ----------------------------------------------------------------
            // AGE MULTIPLIER — 8-branch if/else tower, no named constants
            // ----------------------------------------------------------------
            double ageMultiplier;

            if (request.Age >= 18 && request.Age <= 21)
            {
                ageMultiplier = 2.75;   // young driver surcharge
            }
            else if (request.Age >= 22 && request.Age <= 25)
            {
                ageMultiplier = 1.85;
            }
            else if (request.Age >= 26 && request.Age <= 29)
            {
                ageMultiplier = 1.35;
            }
            else if (request.Age >= 30 && request.Age <= 39)
            {
                ageMultiplier = 1.0;    // base band
            }
            else if (request.Age >= 40 && request.Age <= 49)
            {
                ageMultiplier = 0.95;
            }
            else if (request.Age >= 50 && request.Age <= 59)
            {
                ageMultiplier = 1.05;
            }
            else if (request.Age >= 60 && request.Age <= 69)
            {
                ageMultiplier = 1.25;
            }
            else
            {
                ageMultiplier = 1.65;   // 70+
            }

            // ----------------------------------------------------------------
            // LOCATION MULTIPLIER — switch on free-text city name
            // Breaks on any casing variation not caught by ToUpperInvariant
            // ----------------------------------------------------------------
            double locationMultiplier;

            switch (request.Location.Trim().ToUpperInvariant())
            {
                case "LONDON":
                    locationMultiplier = 1.85;
                    break;
                case "BIRMINGHAM":
                case "MANCHESTER":
                    locationMultiplier = 1.45;
                    break;
                case "LEEDS":
                case "SHEFFIELD":
                    locationMultiplier = 1.25;
                    break;
                case "EDINBURGH":
                case "GLASGOW":
                    locationMultiplier = 1.15;
                    break;
                case "BRISTOL":
                case "CARDIFF":
                    locationMultiplier = 1.10;
                    break;
                default:
                    locationMultiplier = 1.00;  // rural / unrecognised
                    break;
            }

            // ----------------------------------------------------------------
            // VEHICLE POWER MULTIPLIER — another magic-number ladder
            // ----------------------------------------------------------------
            double powerMultiplier;

            if (request.VehiclePowerBhp <= 75)
            {
                powerMultiplier = 0.85;
            }
            else if (request.VehiclePowerBhp <= 110)
            {
                powerMultiplier = 1.00;
            }
            else if (request.VehiclePowerBhp <= 150)
            {
                powerMultiplier = 1.35;
            }
            else if (request.VehiclePowerBhp <= 200)
            {
                powerMultiplier = 1.75;
            }
            else if (request.VehiclePowerBhp <= 300)
            {
                powerMultiplier = 2.25;
            }
            else
            {
                powerMultiplier = 3.15;  // supercar
            }

            // ----------------------------------------------------------------
            // RAW PREMIUM — double arithmetic, binary drift guaranteed
            // e.g. 450.0 * 1.85 * 1.45 * 1.35 = 1623.5587499999999
            // ----------------------------------------------------------------
            double rawPremium = basePremium * ageMultiplier * locationMultiplier * powerMultiplier;

            // ----------------------------------------------------------------
            // TIER ADJUSTMENT — nested if/else with magic thresholds
            // ----------------------------------------------------------------
            double tierAdjustment;
            string insuranceTier;
            string riskBand;

            if (rawPremium < 500)
            {
                tierAdjustment = rawPremium * 0.05;
                insuranceTier  = "Basic";
                riskBand       = "Low";
            }
            else if (rawPremium >= 500 && rawPremium < 1000)
            {
                tierAdjustment = rawPremium * -0.02;
                insuranceTier  = "Standard";
                riskBand       = "Medium";
            }
            else if (rawPremium >= 1000 && rawPremium < 2000)
            {
                tierAdjustment = rawPremium * -0.05;
                insuranceTier  = "Premium";
                riskBand       = "High";
            }
            else
            {
                tierAdjustment = rawPremium * -0.08;
                insuranceTier  = "Elite";
                riskBand       = "Very High";
            }

            double subtotal = rawPremium + tierAdjustment;

            // ----------------------------------------------------------------
            // IPT — 12% magic number; double means 0.12 not exact in binary
            // ----------------------------------------------------------------
            double taxAmount   = subtotal * 0.12;
            double annualTotal = subtotal + taxAmount;

            // ----------------------------------------------------------------
            // MONTHLY SPLIT — floating-point division, further drift
            // ----------------------------------------------------------------
            double monthlyPremium = annualTotal / 12;

            // First-month admin fee: magic number £9.99
            double[] monthlyBreakdown = new double[12];
            monthlyBreakdown[0] = monthlyPremium + 9.99;
            for (int i = 1; i < 12; i++)
            {
                // Loop accumulation — each iteration can compound drift
                monthlyBreakdown[i] = monthlyPremium;
            }

            var response = new QuoteResponse
            {
                MonthlyPremium   = Math.Round(monthlyPremium, 2),
                AnnualPremium    = Math.Round(annualTotal, 2),
                InsuranceTier    = insuranceTier,
                RiskBand         = riskBand,
                BaseAmount       = basePremium,
                AgeLoading       = Math.Round(basePremium * ageMultiplier - basePremium, 2),
                LocationLoading  = Math.Round(basePremium * ageMultiplier * locationMultiplier
                                              - basePremium * ageMultiplier, 2),
                PowerLoading     = Math.Round(rawPremium
                                              - basePremium * ageMultiplier * locationMultiplier, 2),
                TierAdjustment   = Math.Round(tierAdjustment, 2),
                TaxAmount        = Math.Round(taxAmount, 2),
                MonthlyBreakdown = Array.ConvertAll(monthlyBreakdown, v => Math.Round(v, 2))
            };

            // Persist to DB — ignores the injected _quoteRepository, does raw SQL directly
            SaveQuoteToDatabase(request, response);

            // Notify customer — ignores the injected _emailService, does SMTP directly
            SendQuoteConfirmationEmail(request, response);

            // Audit trail — bypasses ILogger, writes directly to file
            WriteAuditLog("QUOTE_GENERATED",
                JsonConvert.SerializeObject(new { request.Age, request.Location, response.AnnualPremium }));

            // Generate report as a side-effect of the calculation
            GeneratePdfReport(request, response);

            _quoteCache[cacheKey] = response;
            _totalQuotesGenerated++;

            return response;
        }

        // ----------------------------------------------------------------
        // PRESENTATION LOGIC — belongs in a view/DTO layer, not the service
        // ----------------------------------------------------------------
        public string GetFormattedQuoteSummary(QuoteResponse response)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== INSURANCE QUOTE SUMMARY ===");
            sb.AppendLine($"Tier: {response.InsuranceTier} | Risk: {response.RiskBand}");
            sb.AppendLine($"Annual Premium:  £{response.AnnualPremium:F2}");
            sb.AppendLine($"Monthly Premium: £{response.MonthlyPremium:F2}");
            sb.AppendLine();
            sb.AppendLine("--- Breakdown ---");
            sb.AppendLine($"  Base Amount:      £{response.BaseAmount:F2}");
            sb.AppendLine($"  Age Loading:      £{response.AgeLoading:F2}");
            sb.AppendLine($"  Location Loading: £{response.LocationLoading:F2}");
            sb.AppendLine($"  Power Loading:    £{response.PowerLoading:F2}");
            sb.AppendLine($"  Tier Adjustment:  £{response.TierAdjustment:F2}");
            sb.AppendLine($"  IPT (12%):        £{response.TaxAmount:F2}");
            sb.AppendLine();
            sb.AppendLine("--- Monthly Schedule ---");
            for (int i = 0; i < response.MonthlyBreakdown.Length; i++)
            {
                string note = i == 0 ? " (incl. £9.99 admin fee)" : "";
                sb.AppendLine($"  Month {i + 1,2}: £{response.MonthlyBreakdown[i]:F2}{note}");
            }
            sb.AppendLine();
            sb.AppendLine($"Total quotes generated this session: {_totalQuotesGenerated}");
            return sb.ToString();
        }

        // ----------------------------------------------------------------
        // DATA ACCESS — should be in QuoteRepository; hardcoded connection string;
        // SQL built via string interpolation → SQL injection on Location field
        // ----------------------------------------------------------------
        private void SaveQuoteToDatabase(QuoteRequest request, QuoteResponse response)
        {
            // Connection string hardcoded in source — credentials in version control
            string connStr = "Server=localhost;Database=InsuranceDB;User Id=sa;Password=P@ssword123;";
            try
            {
                using (var conn = new SqlConnection(connStr))
                {
                    conn.Open();

                    // SQL injection: request.Location is user-supplied free text
                    string sql = $"INSERT INTO Quotes (Age, Location, BHP, AnnualPremium, Tier, CreatedAt) " +
                                 $"VALUES ({request.Age}, '{request.Location}', {request.VehiclePowerBhp}, " +
                                 $"{response.AnnualPremium}, '{response.InsuranceTier}', '{DateTime.Now}')";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception)
            {
                // Swallow DB errors silently — quote still returned to caller
                // TODO: proper error handling (backlog #52)
            }
        }

        // ----------------------------------------------------------------
        // EMAIL — should be in EmailNotificationService; SMTP credentials
        // hardcoded; SSL disabled; blocks the request thread
        // ----------------------------------------------------------------
        private void SendQuoteConfirmationEmail(QuoteRequest request, QuoteResponse response)
        {
            try
            {
                // Hardcoded SMTP config — should come from IConfiguration
                var client = new SmtpClient("smtp.insurance-internal.local", 25)
                {
                    Credentials = new NetworkCredential("noreply@insurance.co.uk", "EmailP@ss2023"),
                    EnableSsl   = false   // internal relay — SSL disabled for "simplicity"
                };

                string body = $"Dear Customer,\n\n" +
                              $"Your quote has been calculated.\n\n" +
                              $"Annual Premium: £{response.AnnualPremium}\n" +
                              $"Insurance Tier: {response.InsuranceTier}\n\n" +
                              $"This is an automated message. Do not reply.";

                // No customer email in QuoteRequest — sends to a hardcoded internal address
                client.Send(
                    "noreply@insurance.co.uk",
                    "quotes@insurance.co.uk",
                    "New Insurance Quote Generated",
                    body);
            }
            catch (Exception ex)
            {
                _logger.LogError("Email dispatch failed: " + ex.Message);
                // Non-blocking — swallowed; customer never notified of failure
            }
        }

        // ----------------------------------------------------------------
        // AUDIT — direct file I/O bypassing ILogger; not thread-safe;
        // AUDIT_LOG_PATH is a hardcoded constant
        // ----------------------------------------------------------------
        private void WriteAuditLog(string eventType, string detail)
        {
            try
            {
                string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{eventType}] {detail}{Environment.NewLine}";
                File.AppendAllText(AUDIT_LOG_PATH, entry);  // not thread-safe under concurrent requests
            }
            catch
            {
                // Cannot log the logging failure — silently ignored
            }
        }

        // ----------------------------------------------------------------
        // REPORT GENERATION — side-effect of Calculate(); uses hardcoded path;
        // was meant to produce PDF (iTextSharp), replaced by text file after
        // licence issues; comment preserved from 2022 email thread
        // ----------------------------------------------------------------
        private void GeneratePdfReport(QuoteRequest request, QuoteResponse response)
        {
            try
            {
                string fileName = $"quote_{request.Age}_{request.Location}_{DateTime.Now:yyyyMMddHHmmss}.txt";
                File.WriteAllText(REPORT_DIR + fileName, GetFormattedQuoteSummary(response));
            }
            catch
            {
                // Non-blocking — report generation failure ignored silently
            }
        }

        // ----------------------------------------------------------------
        // DATA DUPLICATED FROM CONTROLLER — same list defined in two places;
        // out of sync after Birmingham multiplier was updated in the controller
        // ----------------------------------------------------------------
        public List<LocationRisk> GetLocations()
        {
            return new List<LocationRisk>
            {
                new LocationRisk { Name = "London",     Multiplier = 1.85, RiskCategory = "Very High"  },
                new LocationRisk { Name = "Birmingham", Multiplier = 1.45, RiskCategory = "High"       },
                new LocationRisk { Name = "Manchester", Multiplier = 1.45, RiskCategory = "High"       },
                new LocationRisk { Name = "Leeds",      Multiplier = 1.25, RiskCategory = "Medium"     },
                new LocationRisk { Name = "Sheffield",  Multiplier = 1.25, RiskCategory = "Medium"     },
                new LocationRisk { Name = "Edinburgh",  Multiplier = 1.15, RiskCategory = "Low-Medium" },
                new LocationRisk { Name = "Glasgow",    Multiplier = 1.15, RiskCategory = "Low-Medium" },
                new LocationRisk { Name = "Bristol",    Multiplier = 1.10, RiskCategory = "Low"        },
                new LocationRisk { Name = "Cardiff",    Multiplier = 1.10, RiskCategory = "Low"        },
                new LocationRisk { Name = "Other",      Multiplier = 1.00, RiskCategory = "Low"        }
            };
        }

        // ----------------------------------------------------------------
        // DEAD CODE — was used before the switch statement was introduced;
        // marked Obsolete in 2021 but never deleted
        // ----------------------------------------------------------------
        [Obsolete("Use the switch in Calculate() — this method was replaced in sprint 8")]
        private double GetLocationMultiplierLegacy(string location)
        {
            var locationMap = new Dictionary<string, double>();
            locationMap.Add("London", 1.85);
            locationMap.Add("Birmingham", 1.40);   // note: stale value (was 1.40, now 1.45)
            locationMap.Add("Manchester", 1.45);
            // Leeds, Sheffield, Edinburgh, Glasgow — never added; method was abandoned mid-sprint
            if (locationMap.ContainsKey(location))
                return locationMap[location];
            return 1.0;
        }

        public static int GetTotalQuotesGenerated() => _totalQuotesGenerated;

        // Public cache reset — no authentication or authorisation check
        public void ResetCache()
        {
            _quoteCache.Clear();
            _totalQuotesGenerated = 0;
        }
    }

    // ====================================================================
    // HELPER CLASSES — should each be in their own file; placed here for
    // "convenience" during a sprint crunch and never moved out
    // ====================================================================

    public class RateConfig
    {
        public double BasePremium { get; set; }
        public double IptRate     { get; set; }
        public double AdminFee    { get; set; }
    }

    public class LocationRisk
    {
        public string Name         { get; set; }
        public double Multiplier   { get; set; }
        public string RiskCategory { get; set; }
    }

    // Stub — constructor parameter injected into PremiumCalculationService
    // but Send() was never implemented; actual email logic duplicated inline above
    public class EmailNotificationService
    {
        public void Send(string to, string subject, string body)
        {
            throw new NotImplementedException("Email service not yet implemented — see backlog #34");
        }
    }

    // Stub — injected but never called; audit writes go directly to file
    public class AuditLogService
    {
        public void Log(string eventType, string payload) { /* not implemented */ }
    }

    // Stub — injected but never called; persistence goes directly via SqlConnection
    public class QuoteRepository
    {
        public void Save(QuoteRequest request, QuoteResponse response) { /* not implemented */ }
    }
}
