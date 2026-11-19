namespace ServiceDesk.Application.Features.Billing.Results;

public sealed record BillingResult<T>(T? Value, BillingError? Error) where T : class
{
    public static BillingResult<T> Success(T value) => new(value, null);
    public static BillingResult<T> Failure(BillingError error) => new(null, error);
}
