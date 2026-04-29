using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Application.ClientResponses;

public record StackOverflowAnswerResponse(
    [property: JsonPropertyName("items")] IReadOnlyList<StackOverflowAnswer> Items
);

public record StackOverflowAnswer(
    [property: JsonPropertyName("answer_id")] long AnswerId,
    [property: JsonPropertyName("owner")] StackOverflowOwner Owner,
    [property: JsonPropertyName("body")] string? Body,
    [property: JsonPropertyName("creation_date")] long CreationDate
);

public record StackOverflowCommentResponse(
    [property: JsonPropertyName("items")] IReadOnlyList<StackOverflowComment> Items
);

public record StackOverflowComment(
    [property: JsonPropertyName("comment_id")] long CommentId,
    [property: JsonPropertyName("owner")] StackOverflowOwner Owner,
    [property: JsonPropertyName("body")] string? Body,
    [property: JsonPropertyName("creation_date")] long CreationDate
);

public record StackOverflowOwner(
    [property: JsonPropertyName("display_name")] string DisplayName
);
