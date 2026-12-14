namespace ServiceDesk.Application.Common.Results;

public sealed class Result<TValue, TError> where TValue : class where TError : struct, Enum
{
    private readonly TValue? value;

    private Result(TValue value) => this.value = value ?? throw new ArgumentNullException(nameof(value));
    private Result(TError error) => Error = error;

    public TError? Error { get; }
    public TValue Value => value ?? throw new InvalidOperationException($"Cannot read a failed result ({Error}).");

    public static Result<TValue, TError> Success(TValue value) => new(value);
    public static Result<TValue, TError> Failure(TError error) => new(error);
}
