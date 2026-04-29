using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Application.ClientResponses;

public record StackOverflowQuestionResponse(
    [property: JsonPropertyName("items")] IReadOnlyList<StackOverflowQuestion> Items
);

public record StackOverflowQuestion(
    [property: JsonPropertyName("question_id")] long QuestionId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("last_activity_date")] long LastActivityDate
);
