using System.ComponentModel;

namespace DummyAgent.Plugins.RAG;

public class RAGPlugin
{
    [Description("Search the knowledge base for relevant information about policies, FAQs, and procedures")]
    public List<KnowledgeResult> SearchKnowledge(
        [Description("The search query")] string query,
        [Description("The biller ID to filter results")] string? billerId = null,
        [Description("Maximum number of results to return")] int maxResults = 3)
    {
        // Stub: return mock data based on common query patterns
        var results = new List<KnowledgeResult>();

        var queryLower = query.ToLowerInvariant();

        if (queryLower.Contains("payment") || queryLower.Contains("pay"))
        {
            results.Add(new KnowledgeResult(
                Title: "Payment Options",
                Content: "We accept payments via credit card, debit card, bank transfer (ACH), and check. " +
                         "You can pay online through our customer portal, by phone, by mail, or in person at authorized payment locations.",
                Source: "FAQ",
                Relevance: 0.95
            ));
        }

        if (queryLower.Contains("outage") || queryLower.Contains("power"))
        {
            results.Add(new KnowledgeResult(
                Title: "Reporting Outages",
                Content: "To report a power outage, call our 24/7 outage hotline at 1-800-555-0199 or use our mobile app. " +
                         "You can also check the outage map on our website for current outage information in your area.",
                Source: "FAQ",
                Relevance: 0.92
            ));
        }

        if (queryLower.Contains("bill") || queryLower.Contains("charge"))
        {
            results.Add(new KnowledgeResult(
                Title: "Understanding Your Bill",
                Content: "Your bill includes: base service charge, energy usage charges (kWh), applicable taxes, and any fees. " +
                         "The base charge covers infrastructure maintenance. Usage charges are calculated based on your rate plan.",
                Source: "Policy",
                Relevance: 0.88
            ));
        }

        if (queryLower.Contains("disconnect") || queryLower.Contains("shutoff"))
        {
            results.Add(new KnowledgeResult(
                Title: "Disconnection Policy",
                Content: "Service may be disconnected for non-payment after 30 days past due. " +
                         "You will receive a disconnection notice 10 days before scheduled shutoff. " +
                         "Contact us to arrange a payment plan to avoid disconnection.",
                Source: "Policy",
                Relevance: 0.90
            ));
        }

        if (queryLower.Contains("autopay") || queryLower.Contains("automatic"))
        {
            results.Add(new KnowledgeResult(
                Title: "AutoPay Enrollment",
                Content: "AutoPay automatically deducts your bill amount from your chosen payment method on the due date. " +
                         "Enroll through our customer portal or by calling customer service. " +
                         "You can cancel AutoPay at any time with no penalty.",
                Source: "FAQ",
                Relevance: 0.93
            ));
        }

        // Default result if no matches
        if (results.Count == 0)
        {
            results.Add(new KnowledgeResult(
                Title: "General Information",
                Content: "For assistance with your utility account, please visit our customer portal or contact customer service. " +
                         "Our representatives are available Monday-Friday 8am-6pm.",
                Source: "FAQ",
                Relevance: 0.5
            ));
        }

        return results.OrderByDescending(r => r.Relevance).Take(maxResults).ToList();
    }
}

public record KnowledgeResult(
    string Title,
    string Content,
    string Source,
    double Relevance
);
