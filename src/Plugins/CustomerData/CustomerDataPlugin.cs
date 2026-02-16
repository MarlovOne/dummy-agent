using System.ComponentModel;

namespace DummyAgent.Plugins.CustomerData;

public class CustomerDataPlugin
{
    [Description("Get the current account balance for a customer")]
    public AccountBalance GetBalance(
        [Description("The customer's account ID")] string accountId)
    {
        // Stub: return mock data
        return new AccountBalance(
            AccountId: accountId,
            CurrentBalance: 127.45m,
            DueDate: DateOnly.FromDateTime(DateTime.Today.AddDays(14)),
            PastDue: false
        );
    }

    [Description("Get payment history for a customer")]
    public List<Payment> GetPaymentHistory(
        [Description("The customer's account ID")] string accountId,
        [Description("Number of recent payments to retrieve")] int limit = 5)
    {
        // Stub: return mock data
        return
        [
            new Payment(DateOnly.FromDateTime(DateTime.Today.AddDays(-30)), 95.00m, "Credit Card", "Completed"),
            new Payment(DateOnly.FromDateTime(DateTime.Today.AddDays(-60)), 102.50m, "Bank Transfer", "Completed"),
            new Payment(DateOnly.FromDateTime(DateTime.Today.AddDays(-90)), 88.75m, "Credit Card", "Completed")
        ];
    }

    [Description("Get AutoPay enrollment status for a customer")]
    public AutoPayStatus GetAutoPayStatus(
        [Description("The customer's account ID")] string accountId)
    {
        // Stub: return mock data
        return new AutoPayStatus(
            IsEnrolled: true,
            PaymentMethod: "Credit Card ending in 4242",
            NextPaymentDate: DateOnly.FromDateTime(DateTime.Today.AddDays(14))
        );
    }
}

public record AccountBalance(
    string AccountId,
    decimal CurrentBalance,
    DateOnly DueDate,
    bool PastDue
);

public record Payment(
    DateOnly Date,
    decimal Amount,
    string Method,
    string Status
);

public record AutoPayStatus(
    bool IsEnrolled,
    string? PaymentMethod,
    DateOnly? NextPaymentDate
);
