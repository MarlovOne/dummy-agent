using System.ComponentModel.DataAnnotations;

namespace DummyAgent.Core.Orchestration;

public class VerifiedQuestionsOptions
{
    public const string SectionName = "VerifiedQuestions";

    [Required]
    public string Path { get; set; } = "config/verified-questions.json";
}
