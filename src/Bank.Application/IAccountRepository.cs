using Bank.Domain;

namespace Bank.Application;

/// <summary>
/// Persists a withdrawal as one atomic operation. 
/// </summary>
public interface IAccountRepository
{
    Task<WithdrawalResult> WithdrawAsync(
        long accountId,
        decimal amount,
        string currency,
        string? idempotencyKey,
        CancellationToken ct);
}
