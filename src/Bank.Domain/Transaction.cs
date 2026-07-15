namespace Bank.Domain;

/// <summary>The only transaction type required by this bounded exercise.</summary>
public enum TransactionType { Withdrawal }

/// <summary>Immutable audit record of a committed balance change.</summary>
public sealed record Transaction(
    Guid Id,
    long AccountId,
    decimal Amount,
    string Currency,
    TransactionType Type,
    DateTimeOffset OccurredAt,
    string? IdempotencyKey);

/// <summary>Outcome of the repository's atomic withdrawal operation.</summary>
public enum WithdrawalStatus
{
    Succeeded,
    AlreadyProcessed,
    AccountNotFound,
    InsufficientFunds,
    CurrencyMismatch,
    IdempotencyConflict
}

/// <summary>Repository result, including the stable audit id for successful or repeated calls.</summary>
public sealed record WithdrawalResult(WithdrawalStatus Status, Guid? TransactionId = null);

/// <summary>A withdrawal event awaiting delivery to the external message broker.</summary>
public sealed record OutboxMessage(Guid Id, WithdrawalEvent Event, bool Published = false);
