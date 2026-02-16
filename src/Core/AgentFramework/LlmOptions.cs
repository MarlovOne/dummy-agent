using System.ComponentModel.DataAnnotations;

namespace DummyAgent.Core.AgentFramework;

public class LlmOptions
{
    public const string SectionName = "LLM";

    [Required]
    public string Provider { get; set; } = "AzureOpenAI";

    public AzureOpenAIOptions? AzureOpenAI { get; set; }
    public OpenAIOptions? OpenAI { get; set; }
    public HuggingFaceOptions? HuggingFace { get; set; }
}

public class AzureOpenAIOptions
{
    public string? Endpoint { get; set; }
    public string? ApiKey { get; set; }
    public string DeploymentName { get; set; } = "gpt-4";
}

public class OpenAIOptions
{
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gpt-4";
    public string? Endpoint { get; set; }
}

public class HuggingFaceOptions
{
    public string? ApiKey { get; set; }
    public string? Endpoint { get; set; }
    public string Model { get; set; } = "meta-llama/Llama-3.3-70B-Instruct";
}
