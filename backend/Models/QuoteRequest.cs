using System.ComponentModel.DataAnnotations;

namespace RiskPremiumCalculator.API.Models
{
    public class QuoteRequest
    {
        [Required]
        [Range(18, 100, ErrorMessage = "Age must be between 18 and 100.")]
        public int Age { get; set; }

        [Required]
        [StringLength(50, MinimumLength = 2)]
        public string Location { get; set; }

        [Required]
        [Range(50, 1000, ErrorMessage = "Vehicle power must be between 50 and 1000 BHP.")]
        public int VehiclePowerBhp { get; set; }
    }
}
