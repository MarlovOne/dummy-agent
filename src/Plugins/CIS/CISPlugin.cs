using System.ComponentModel;

namespace DummyAgent.Plugins.CIS;

public class CISPlugin
{
    [Description("Get usage history for a customer's account")]
    public List<UsageRecord> GetUsageHistory(
        [Description("The customer's account ID")] string accountId,
        [Description("Number of months of history to retrieve")] int months = 6)
    {
        // Stub: return mock data
        var records = new List<UsageRecord>();
        var baseDate = DateTime.Today;

        for (int i = 0; i < months; i++)
        {
            var date = baseDate.AddMonths(-i);
            records.Add(new UsageRecord(
                BillingPeriod: $"{date:MMMM yyyy}",
                UsageKwh: 450 + Random.Shared.Next(-50, 100),
                Cost: 85.00m + Random.Shared.Next(-10, 20)
            ));
        }

        return records;
    }

    [Description("Get the latest meter reading for a customer")]
    public MeterReading GetMeterReading(
        [Description("The customer's account ID")] string accountId)
    {
        // Stub: return mock data
        return new MeterReading(
            MeterId: "MTR-" + accountId[..Math.Min(6, accountId.Length)],
            ReadingDate: DateOnly.FromDateTime(DateTime.Today.AddDays(-3)),
            ReadingValue: 45678,
            Unit: "kWh",
            ReadingType: "Actual"
        );
    }

    [Description("Get the rate plan for a customer's account")]
    public RatePlan GetRatePlan(
        [Description("The customer's account ID")] string accountId)
    {
        // Stub: return mock data
        return new RatePlan(
            PlanId: "RESIDENTIAL-STANDARD",
            PlanName: "Residential Standard Rate",
            RatePerKwh: 0.12m,
            BaseCharge: 15.00m,
            EffectiveDate: new DateOnly(2024, 1, 1)
        );
    }
}

public record UsageRecord(
    string BillingPeriod,
    int UsageKwh,
    decimal Cost
);

public record MeterReading(
    string MeterId,
    DateOnly ReadingDate,
    int ReadingValue,
    string Unit,
    string ReadingType
);

public record RatePlan(
    string PlanId,
    string PlanName,
    decimal RatePerKwh,
    decimal BaseCharge,
    DateOnly EffectiveDate
);
