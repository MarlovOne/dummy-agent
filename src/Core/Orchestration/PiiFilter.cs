using System.Text.RegularExpressions;

namespace DummyAgent.Core.Orchestration;

public partial class PiiFilter
{
    public string Mask(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var result = text;

        // Mask SSN (XXX-XX-XXXX or XXXXXXXXX)
        result = SsnWithDashesRegex().Replace(result, "***-**-****");
        result = SsnWithoutDashesRegex().Replace(result, "***-**-****");

        // Mask account numbers (8-12 digit sequences)
        result = AccountNumberRegex().Replace(result, match =>
        {
            var length = match.Value.Length;
            return "****" + match.Value[^4..];
        });

        // Mask credit card numbers (16 digits with or without spaces/dashes)
        result = CreditCardRegex().Replace(result, "****-****-****-$4");

        // Mask phone numbers
        result = PhoneNumberRegex().Replace(result, "(***) ***-$3");

        // Mask email addresses
        result = EmailRegex().Replace(result, match =>
        {
            var atIndex = match.Value.IndexOf('@');
            var domain = match.Value[atIndex..];
            return "***" + domain;
        });

        return result;
    }

    [GeneratedRegex(@"\b\d{3}-\d{2}-\d{4}\b")]
    private static partial Regex SsnWithDashesRegex();

    [GeneratedRegex(@"\b(?<!\d)\d{9}(?!\d)\b")]
    private static partial Regex SsnWithoutDashesRegex();

    [GeneratedRegex(@"\b\d{8,12}\b")]
    private static partial Regex AccountNumberRegex();

    [GeneratedRegex(@"\b(\d{4})[-\s]?(\d{4})[-\s]?(\d{4})[-\s]?(\d{4})\b")]
    private static partial Regex CreditCardRegex();

    [GeneratedRegex(@"\(?\d{3}\)?[-.\s]?\d{3}[-.\s]?(\d{4})")]
    private static partial Regex PhoneNumberRegex();

    [GeneratedRegex(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b")]
    private static partial Regex EmailRegex();
}
