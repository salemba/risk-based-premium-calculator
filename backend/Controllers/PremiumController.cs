using System;
using System.IO;
using Microsoft.AspNetCore.Mvc;
using RiskPremiumCalculator.API.Models;
using RiskPremiumCalculator.API.Services;

namespace RiskPremiumCalculator.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PremiumController : ControllerBase
    {
        private readonly PremiumCalculationService _calculationService;

        public PremiumController(PremiumCalculationService calculationService)
        {
            _calculationService = calculationService;
        }

        /// <summary>
        /// Calculate a monthly insurance premium based on driver/vehicle profile.
        /// </summary>
        [HttpPost("calculate")]
        [ProducesResponseType(typeof(QuoteResponse), 200)]
        [ProducesResponseType(400)]
        public IActionResult Calculate([FromBody] QuoteRequest request)
        {
            // ----------------------------------------------------------------
            // BUSINESS VALIDATION IN HTTP LAYER — duplicated from model
            // annotations and from PremiumCalculationService; three places
            // now own the same rule with slightly different bounds
            // ----------------------------------------------------------------
            if (request == null)
                return BadRequest("Request body cannot be null");

            if (request.Age < 17 || request.Age > 99)
                return BadRequest("Age must be between 17 and 99");

            if (request.VehiclePowerBhp <= 0 || request.VehiclePowerBhp > 2000)
                return BadRequest("Vehicle power must be between 1 and 2000 BHP");

            if (string.IsNullOrWhiteSpace(request.Location) || request.Location.Length < 2)
                return BadRequest("Location must be at least 2 characters");

            // ----------------------------------------------------------------
            // AUDIT LOGGING DIRECT FROM CONTROLLER — bypasses service layer
            // and ILogger; same pattern as WriteAuditLog() in the service
            // ----------------------------------------------------------------
            try
            {
                string logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] CALCULATE REQUEST " +
                                  $"Age={request.Age} Location={request.Location} " +
                                  $"BHP={request.VehiclePowerBhp}{Environment.NewLine}";
                System.IO.File.AppendAllText(@"C:\InsuranceApp\logs\requests.log", logEntry);
            }
            catch { /* non-blocking */ }

            try
            {
                var result = _calculationService.Calculate(request);

                // ----------------------------------------------------------------
                // BUSINESS RULE IN HTTP LAYER — premium cap logic belongs in
                // the service; applying it here leaves MonthlyBreakdown and all
                // loading fields inconsistent with the capped AnnualPremium
                // ----------------------------------------------------------------
                if (result.AnnualPremium > 10000)
                {
                    result.AnnualPremium  = 9999.99;
                    result.MonthlyPremium = Math.Round(9999.99 / 12, 2);
                    // MonthlyBreakdown, AgeLoading, etc. are now stale — not recalculated
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                // Returns raw exception message to the client — information disclosure risk
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Returns the list of recognised city codes and their risk multipliers.
        /// Data duplicated from PremiumCalculationService.GetLocations() — kept in sync manually.
        /// </summary>
        [HttpGet("locations")]
        [ProducesResponseType(200)]
        public IActionResult GetLocations()
        {
            // Same data as PremiumCalculationService.GetLocations(), defined a second time.
            // Birmingham multiplier was updated here to 1.50 but not in the service (1.45).
            var locations = new[]
            {
                new { Name = "London",     Multiplier = 1.85 },
                new { Name = "Birmingham", Multiplier = 1.50 }, // updated here; service still has 1.45
                new { Name = "Manchester", Multiplier = 1.45 },
                new { Name = "Leeds",      Multiplier = 1.25 },
                new { Name = "Sheffield",  Multiplier = 1.25 },
                new { Name = "Edinburgh",  Multiplier = 1.15 },
                new { Name = "Glasgow",    Multiplier = 1.15 },
                new { Name = "Bristol",    Multiplier = 1.10 },
                new { Name = "Cardiff",    Multiplier = 1.10 },
                new { Name = "Other",      Multiplier = 1.00 }
            };
            return Ok(locations);
        }

        /// <summary>
        /// Exposes internal session statistics — no authorisation check.
        /// </summary>
        [HttpGet("stats")]
        public IActionResult GetStats()
        {
            return Ok(new
            {
                TotalQuotes = PremiumCalculationService.GetTotalQuotesGenerated(),
                GeneratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
        }

        /// <summary>
        /// Clears the quote cache. No authentication required.
        /// </summary>
        [HttpDelete("cache")]
        public IActionResult ClearCache()
        {
            _calculationService.ResetCache();
            return Ok("Cache cleared");
        }
    }
}
