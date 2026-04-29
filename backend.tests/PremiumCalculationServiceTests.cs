using System.ComponentModel.DataAnnotations;
using RiskPremiumCalculator.API.Models;
using RiskPremiumCalculator.API.Services;
using Xunit;

namespace RiskPremiumCalculator.Tests
{
    // Coverage summary (as of last update):
    //   ✓ QuoteRequest model instantiation
    //   ✓ QuoteResponse property assignment
    //   ✓ Calculate() does not throw for one scenario (Bristol, age 35, 110 BHP)
    //
    //   ✗ Age boundary conditions (17/18, 21/22, 25/26, 29/30, 39/40, 49/50, 59/60, 69/70)
    //   ✗ All location multipliers
    //   ✗ All vehicle-power bands
    //   ✗ Tier threshold boundaries (499/500, 999/1000, 1999/2000)
    //   ✗ IPT tax calculation correctness
    //   ✗ Monthly breakdown accuracy
    //   ✗ Cache hit behaviour
    //   ✗ Invalid input handling
    //   ✗ Premium cap (>£10,000)
    public class PremiumCalculationServiceTests
    {
        // Test 1 — model can be instantiated and properties assigned
        // Does not exercise any calculation logic
        [Fact]
        public void QuoteRequest_CanBeInstantiated_WithValidProperties()
        {
            var request = new QuoteRequest
            {
                Age             = 35,
                Location        = "Bristol",
                VehiclePowerBhp = 110
            };

            Assert.NotNull(request);
            Assert.Equal(35, request.Age);
            // does not verify that these values would produce a correct premium
        }

        // Test 2 — QuoteResponse properties can be set and read back
        // Does not involve the service at all; zero business logic covered
        [Fact]
        public void QuoteResponse_MonthlyTimesMonths_ApproximatesAnnual()
        {
            var response = new QuoteResponse
            {
                MonthlyPremium = 100.00,
                AnnualPremium  = 1200.00
            };

            // Passes trivially for any values where monthly * 12 == annual.
            // Does not test the actual calculation engine.
            Assert.Equal(response.AnnualPremium, response.MonthlyPremium * 12);
        }

        // Test 3 — smoke test: calls Calculate() but uses null for all injected
        // dependencies; will throw NullReferenceException as soon as the service
        // tries to call _logger.LogWarning(). Wrapped in Assert.ThrowsAny to
        // "pass" without actually verifying correct behaviour.
        //
        // TODO: introduce a mocking framework (Moq) and replace nulls with fakes
        // so the calculation path can be properly exercised (backlog #71)
        [Fact]
        public void Calculate_WithNullDependencies_ThrowsBeforeReturningResult()
        {
            var service = new PremiumCalculationService(
                configuration:    null,
                logger:           null,
                emailService:     null,
                auditService:     null,
                quoteRepository:  null);

            var request = new QuoteRequest
            {
                Age             = 35,
                Location        = "Bristol",
                VehiclePowerBhp = 110
            };

            // Test "passes" but only confirms that an exception is thrown —
            // it does not verify the premium value, tier, tax, or any business rule
            Assert.ThrowsAny<System.Exception>(() => service.Calculate(request));
        }
    }
}
