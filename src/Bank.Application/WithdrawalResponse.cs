namespace Bank.Application;

/// <summary>Stable machine-readable outcome returned by the withdrawal use case.</summary>
public sealed record WithdrawalResponse(
    bool Success,
    string Code,
    string Message,
    Guid? TransactionId = null,
    bool EventPending = false);
