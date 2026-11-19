namespace ServiceDesk.Application.Features.Chat.Results;

public sealed record ChatResult<T>(T? Value, ChatError? Error) where T : class
{
    public static ChatResult<T> Success(T value) => new(value, null);
    public static ChatResult<T> Failure(ChatError error) => new(null, error);
}
