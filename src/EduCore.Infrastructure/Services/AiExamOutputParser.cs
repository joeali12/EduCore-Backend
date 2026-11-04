using System.Text.Json;
using EduCore.Domain.Common;

namespace EduCore.Infrastructure.Services;

internal sealed record GeneratedExamQuestion(string Text, decimal Marks, string? AnswerKey);

internal sealed record GeneratedExam(string Title, string? Instructions, IReadOnlyList<GeneratedExamQuestion> Questions);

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

            return new GeneratedExamQuestion(x.Text.Trim(), x.Marks, string.IsNullOrWhiteSpace(x.AnswerKey) ? null : x.AnswerKey.Trim());
        }).ToList();

        return new GeneratedExam(
            string.IsNullOrWhiteSpace(payload.Title) ? "AI draft exam" : payload.Title.Trim(),
            string.IsNullOrWhiteSpace(payload.Instructions) ? null : payload.Instructions.Trim(),
            questions);
    }

    private sealed record Payload(string? Title, string? Instructions, List<QuestionPayload>? Questions);

    private sealed record QuestionPayload(string? Text, decimal Marks, string? AnswerKey);
}
