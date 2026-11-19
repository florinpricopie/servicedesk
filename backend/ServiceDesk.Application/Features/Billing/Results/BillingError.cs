namespace ServiceDesk.Application.Features.Billing.Results;

public enum BillingError
{
    Forbidden,
    Unauthorized,
    Disabled,
    ProviderUnavailable,
    InvalidSignature,
    LiveMode,
    PurchasePending,
    PurchaseMismatch,
    PurchaseNotFound
}
