namespace RiskPremiumCalculator.API.Models
{
    public class QuoteResponse
    {
        public double MonthlyPremium { get; set; }
        public double AnnualPremium { get; set; }
        public string InsuranceTier { get; set; }
        public double BaseAmount { get; set; }
        public double AgeLoading { get; set; }
        public double LocationLoading { get; set; }
        public double PowerLoading { get; set; }
        public double TierAdjustment { get; set; }
        public double TaxAmount { get; set; }
        public string RiskBand { get; set; }

        // Breakdown chart data points
        public double[] MonthlyBreakdown { get; set; }
    }
}
