namespace Bank.Application;

/// <summary>Application command for withdrawing money from one account.</summary>
/// <param name="AccountId">Positive identifier of the account to debit.</param>
/// <param name="Amount">Positive monetary amount in the account's currency.</param>
/// <param name="Currency">ZAR is the API default.</param>
/// <param name="IdempotencyKey">Optional generated key used to safely retry the same request.</param>
public sealed record WithdrawalRequest(
    long AccountId,
    decimal Amount,
    string Currency = "ZAR",
    string? IdempotencyKey = null);
