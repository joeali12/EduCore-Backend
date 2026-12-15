using System.Text.Json;
using EduCore.Domain.Common;

namespace EduCore.Infrastructure.Services;

internal sealed record GeneratedExamQuestion(
    string Text,
    decimal Marks,
    string? AnswerKey,
    string QuestionType = "short_answer",
    string Difficulty = "medium",
    IReadOnlyList<string>? Options = null);

internal sealed record GeneratedExam(
    string Title,
    string? Instructions,
    IReadOnlyList<GeneratedExamQuestion> Questions,
    bool GroundedInNotes = false);

internal static class AiExamOutputParser
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static GeneratedExam Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new DomainException("AI_OUTPUT_EMPTY", "The AI provider returned an empty response.");
        }

        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(json, Options);
        }
        catch (JsonException)
        {
            throw new DomainException("AI_OUTPUT_INVALID", "The AI provider returned malformed JSON.");
        }

        if (payload is null || payload.Questions is null || payload.Questions.Count == 0)
        {
            throw new DomainException("AI_OUTPUT_INVALID", "The AI response contains no questions.");
        }

        var questions = payload.Questions.Select(x =>
        {
            if (string.IsNullOrWhiteSpace(x.Text) || x.Marks <= 0)
            {
                throw new DomainException("AI_OUTPUT_INVALID", "Every generated question must have text and positive marks.");
            }

            var qtype = string.IsNullOrWhiteSpace(x.QuestionType) ? "short_answer" : x.QuestionType.Trim().ToLowerInvariant();
            var difficulty = string.IsNullOrWhiteSpace(x.Difficulty) ? "medium" : x.Difficulty.Trim().ToLowerInvariant();
            var options = x.Options?.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim()).ToList() ?? [];

            return new GeneratedExamQuestion(
                x.Text.Trim(),
                x.Marks,
                string.IsNullOrWhiteSpace(x.AnswerKey) ? null : x.AnswerKey.Trim(),
                qtype,
                difficulty,
                options);
        }).ToList();

        return new GeneratedExam(
            string.IsNullOrWhiteSpace(payload.Title) ? "AI draft exam" : payload.Title.Trim(),
            string.IsNullOrWhiteSpace(payload.Instructions) ? null : payload.Instructions.Trim(),
            questions,
            payload.GroundedInNotes ?? false);
    }

    private sealed record Payload(string? Title, string? Instructions, List<QuestionPayload>? Questions, bool? GroundedInNotes = null);

    private sealed record QuestionPayload(
        string? Text,
        decimal Marks,
        string? AnswerKey,
        string? QuestionType = null,
        string? Difficulty = null,
        List<string>? Options = null);
}
