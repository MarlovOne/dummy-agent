using System.Text;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using DummyAgent.Domain.Models;

namespace DummyAgent.Core.AgentFramework;

/// <summary>
/// AIContextProvider that automatically extracts credentials from conversation
/// and injects known context before each agent invocation.
/// </summary>
internal sealed class CustomerMemory : AIContextProvider
{
    private readonly IChatClient _chatClient;
    private readonly ILogger<CustomerMemory>? _logger;
    public ConversationContext Context { get; private set; }

    public CustomerMemory(IChatClient chatClient, ILogger<CustomerMemory>? logger = null, ConversationContext? context = null)
    {
        _chatClient = chatClient;
        _logger = logger;
        Context = context ?? new ConversationContext(Guid.NewGuid().ToString());
    }

    /// <summary>
    /// Deserialize from saved state (for thread resumption).
    /// </summary>
    public CustomerMemory(
        IChatClient chatClient,
        JsonElement serializedState,
        ILogger<CustomerMemory>? logger = null,
        JsonSerializerOptions? jsonSerializerOptions = null)
    {
        _chatClient = chatClient;
        _logger = logger;
        Context = serializedState.ValueKind == JsonValueKind.Object
            ? serializedState.Deserialize<ConversationContext>(jsonSerializerOptions)!
            : new ConversationContext(Guid.NewGuid().ToString());
    }

    /// <summary>
    /// Extract credentials AFTER agent responds - only when awaiting and only what's missing.
    /// </summary>
    protected override async ValueTask InvokedCoreAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default)
    {
        _logger?.LogDebug("[CustomerMemory] InvokedAsync called - AwaitingCredentials={Awaiting}", Context.AwaitingCredentials);

        // Only extract if we're awaiting credentials and user sent a message
        if (!Context.AwaitingCredentials ||
            !context.RequestMessages.Any(m => m.Role == ChatRole.User))
        {
            _logger?.LogDebug("[CustomerMemory] InvokedAsync skipped - not awaiting or no user message");
            return;
        }

        // Build targeted extraction prompt based on what we're missing
        var missing = new List<string>();
        var pending = Context.PendingCredentials;

        if (pending?.AccountNumber is null) missing.Add("account number");
        if (pending?.Last4Ssn is null) missing.Add("last 4 SSN digits");
        if (pending?.ZipCode is null) missing.Add("ZIP code");
        if (pending?.Pin is null) missing.Add("PIN");

        if (missing.Count == 0)
        {
            _logger?.LogDebug("[CustomerMemory] InvokedAsync skipped - no missing credentials");
            return;
        }

        _logger?.LogInformation("[CustomerMemory] InvokedAsync extracting credentials - missing: {Missing}", string.Join(", ", missing));

        // Get the last user message for extraction
        var lastUserMessage = context.RequestMessages
            .LastOrDefault(m => m.Role == ChatRole.User)?.Text;

        if (string.IsNullOrEmpty(lastUserMessage))
        {
            _logger?.LogDebug("[CustomerMemory] InvokedAsync - no user message to extract from");
            return;
        }

        var extractionPrompt = $$"""
            Extract credentials from this user message. Return ONLY valid JSON, no other text.

            User message: "{{lastUserMessage}}"

            Look for: {{string.Join(", ", missing)}}.

            Return JSON in this exact format:
            {"accountNumber": null, "last4Ssn": null, "zipCode": null, "pin": null}

            Rules:
            - Set field to the value if found, otherwise null
            - Account numbers are typically 10 digits
            - SSN last 4 is exactly 4 digits
            - ZIP codes are 5 digits
            - PINs are 4 digits
            - Return ONLY the JSON object, nothing else
            """;

        try
        {
            var extractionResult = await _chatClient.GetResponseAsync(
                extractionPrompt,
                cancellationToken: cancellationToken);

            var responseText = extractionResult.Text?.Trim();
            _logger?.LogDebug("[CustomerMemory] InvokedAsync raw extraction response: {Response}", responseText);

            if (!string.IsNullOrEmpty(responseText))
            {
                var extracted = TryParseCredentials(responseText);

                if (extracted?.HasAny == true)
                {
                    _logger?.LogInformation(
                        "[CustomerMemory] InvokedAsync extracted - Account={Account}, SSN={Ssn}, ZIP={Zip}, PIN={Pin}",
                        extracted.AccountNumber ?? "(none)",
                        extracted.Last4Ssn ?? "(none)",
                        extracted.ZipCode ?? "(none)",
                        extracted.Pin ?? "(none)");
                    Context = Context.WithPendingCredentials(extracted);
                }
                else
                {
                    _logger?.LogDebug("[CustomerMemory] InvokedAsync - no credentials found in response");
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "[CustomerMemory] InvokedAsync extraction failed");
        }
    }

    /// <summary>
    /// Inject known context BEFORE agent processes the message.
    /// </summary>
    protected override ValueTask<AIContext> InvokingCoreAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        _logger?.LogDebug(
            "[CustomerMemory] InvokingAsync called - AuthLevel={AuthLevel}, RequiredAuthLevel={Required}",
            Context.AuthLevel, Context.RequiredAuthLevel);

        var sb = new StringBuilder();

        // Inject verified customer info
        if (Context.VerifiedCustomerName is not null)
            sb.AppendLine($"Customer: {Context.VerifiedCustomerName}");
        if (Context.AccountId is not null)
            sb.AppendLine($"Account: {Context.AccountId}");
        if (Context.AuthLevel > AuthenticationLevel.None)
            sb.AppendLine($"Current auth level: {Context.AuthLevel}");

        // Inject auth requirements when verification is needed
        if (Context.RequiredAuthLevel > Context.AuthLevel)
        {
            _logger?.LogInformation(
                "[CustomerMemory] InvokingAsync injecting auth requirements - Required={Required}, Current={Current}",
                Context.RequiredAuthLevel, Context.AuthLevel);

            sb.AppendLine();
            sb.AppendLine("*** STOP - AUTHENTICATION REQUIRED ***");
            sb.AppendLine("DO NOT call any tools. DO NOT access account data.");
            sb.AppendLine("You MUST verify the customer's identity FIRST.");
            sb.AppendLine();

            // Describe what's needed for each level
            if (Context.RequiredAuthLevel == AuthenticationLevel.Basic)
            {
                sb.AppendLine("Ask the customer to provide:");
                sb.AppendLine("1. Their account number (10 digits)");
                sb.AppendLine("2. PLUS either: last 4 digits of SSN OR ZIP code on file");
            }
            else if (Context.RequiredAuthLevel == AuthenticationLevel.Elevated)
            {
                sb.AppendLine("Ask the customer for their 4-digit account PIN.");
            }

            // Show what we already have
            var p = Context.PendingCredentials;
            if (p?.HasAny == true)
            {
                sb.AppendLine();
                sb.AppendLine("Already collected:");
                if (p.AccountNumber is not null) sb.AppendLine($"- Account number: {p.AccountNumber}");
                if (p.Last4Ssn is not null) sb.AppendLine($"- SSN last 4: {p.Last4Ssn}");
                if (p.ZipCode is not null) sb.AppendLine($"- ZIP code: {p.ZipCode}");
                if (p.Pin is not null) sb.AppendLine($"- PIN: {p.Pin}");
            }

            sb.AppendLine();
            sb.AppendLine("Respond ONLY with a request for the missing credentials. Do not proceed with their request yet.");
        }

        var instructions = sb.Length > 0 ? sb.ToString() : null;

        if (instructions is not null)
        {
            _logger?.LogDebug("[CustomerMemory] InvokingAsync injecting instructions:\n{Instructions}", instructions);
        }
        else
        {
            _logger?.LogDebug("[CustomerMemory] InvokingAsync - no instructions to inject");
        }

        return new ValueTask<AIContext>(new AIContext
        {
            Instructions = instructions
        });
    }

    public override JsonElement Serialize(JsonSerializerOptions? jsonSerializerOptions = null)
        => JsonSerializer.SerializeToElement(Context, jsonSerializerOptions);

    /// <summary>
    /// Helper to update context from orchestrator.
    /// </summary>
    public void UpdateContext(ConversationContext newContext) => Context = newContext;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Try to parse credentials from response - JSON first, then regex fallback.
    /// </summary>
    private PendingCredentials? TryParseCredentials(string response)
    {
        // Try JSON first
        try
        {
            // Handle case where response might have markdown code blocks
            var jsonText = response;
            if (jsonText.Contains("```"))
            {
                var start = jsonText.IndexOf('{');
                var end = jsonText.LastIndexOf('}');
                if (start >= 0 && end > start)
                {
                    jsonText = jsonText.Substring(start, end - start + 1);
                }
            }

            var parsed = JsonSerializer.Deserialize<PendingCredentials>(jsonText, JsonOptions);
            if (parsed is not null)
            {
                _logger?.LogDebug("[CustomerMemory] TryParseCredentials - parsed as JSON");
                return parsed;
            }
        }
        catch (JsonException)
        {
            _logger?.LogDebug("[CustomerMemory] TryParseCredentials - JSON parse failed, trying regex");
        }

        // Fallback to regex extraction from raw text
        string? accountNumber = null;
        string? last4Ssn = null;
        string? zipCode = null;
        string? pin = null;

        // Account number: 10 digits
        var accountMatch = System.Text.RegularExpressions.Regex.Match(response, @"\b(\d{10})\b");
        if (accountMatch.Success)
            accountNumber = accountMatch.Groups[1].Value;

        // PIN: 4 digits (look for "pin" context)
        var pinMatch = System.Text.RegularExpressions.Regex.Match(response, @"(?:pin|PIN)[^\d]*(\d{4})\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (pinMatch.Success)
            pin = pinMatch.Groups[1].Value;

        // SSN last 4: 4 digits with SSN context
        var ssnMatch = System.Text.RegularExpressions.Regex.Match(response, @"(?:ssn|SSN|social)[^\d]*(\d{4})\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (ssnMatch.Success)
            last4Ssn = ssnMatch.Groups[1].Value;

        // ZIP: 5 digits with zip context
        var zipMatch = System.Text.RegularExpressions.Regex.Match(response, @"(?:zip|ZIP)[^\d]*(\d{5})\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (zipMatch.Success)
            zipCode = zipMatch.Groups[1].Value;

        if (accountNumber is not null || last4Ssn is not null || zipCode is not null || pin is not null)
        {
            _logger?.LogDebug("[CustomerMemory] TryParseCredentials - extracted via regex");
            return new PendingCredentials(accountNumber, last4Ssn, zipCode, pin);
        }

        return null;
    }
}
