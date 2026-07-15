using System.Diagnostics;
using Bank.Domain;

namespace Bank.Application;

/// <summary>
/// Validates a request, delegates the atomic financial write to the repository,
/// and attempts delivery of every pending outbox event.
/// </summary>
public sealed class WithdrawalService
{
    private static readonly ActivitySource ActivitySource = new("Bank.Application");
    private readonly IAccountRepository _accounts;
    private readonly ITransactionRepository _transactions;
    private readonly IEventPublisher _publisher;

    public WithdrawalService(
        IAccountRepository accounts,
        ITransactionRepository transactions,
        IEventPublisher publisher)
    {
        _accounts = accounts;
        _transactions = transactions;
        _publisher = publisher;
    }

    public async Task<WithdrawalResponse> WithdrawAsync(WithdrawalRequest request, CancellationToken ct = default)
    {
        using var activity = ActivitySource.StartActivity("withdraw");
        activity?.SetTag("bank.account.id", request.AccountId);
        activity?.SetTag("bank.currency", request.Currency);

        var validationError = Validate(request);
        if (validationError is not null)
            return validationError;

        var currency = request.Currency.Trim().ToUpperInvariant();
        var key = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        var result = await _accounts.WithdrawAsync(request.AccountId, request.Amount, currency, key, ct);

        if (result.Status is not (WithdrawalStatus.Succeeded or WithdrawalStatus.AlreadyProcessed))
            return MapFailure(result);

        var eventPending = !await PublishPendingEventsAsync(ct);
        activity?.SetTag("bank.withdrawal.status", result.Status.ToString());
        activity?.SetTag("bank.event.pending", eventPending);

        return new WithdrawalResponse(
            true,
            result.Status == WithdrawalStatus.Succeeded ? "withdrawal_succeeded" : "already_processed",
            result.Status == WithdrawalStatus.Succeeded ? "Withdrawal successful." : "Already processed (idempotent).",
            result.TransactionId,
            eventPending);
    }

    private static WithdrawalResponse? Validate(WithdrawalRequest request)
    {
        if (request.AccountId <= 0)
            return new(false, "invalid_account_id", "Account id must be positive.");
        if (request.Amount <= 0)
            return new(false, "invalid_amount", "Amount must be positive.");
        if (string.IsNullOrWhiteSpace(request.Currency) || request.Currency.Trim().Length != 3)
            return new(false, "invalid_currency", "Currency must be a three-letter ISO code.");
        if (request.IdempotencyKey?.Length > 128)
            return new(false, "invalid_idempotency_key", "Idempotency key cannot exceed 128 characters.");
        return null;
    }

    private static WithdrawalResponse MapFailure(WithdrawalResult result) => result.Status switch
    {
        WithdrawalStatus.AccountNotFound => new(false, "account_not_found", "Account not found."),
        WithdrawalStatus.InsufficientFunds => new(false, "insufficient_funds", "Insufficient funds."),
        WithdrawalStatus.CurrencyMismatch => new(false, "currency_mismatch", "Withdrawal currency does not match account currency."),
        WithdrawalStatus.IdempotencyConflict => new(false, "idempotency_conflict", "Idempotency key was already used for a different request."),
        _ => throw new InvalidOperationException($"Unsupported withdrawal status: {result.Status}")
    };

    private async Task<bool> PublishPendingEventsAsync(CancellationToken ct)
    {
        try
        {
            foreach (var message in await _transactions.GetPendingEventsAsync(ct))
            {
                await _publisher.PublishAsync(message.Event, ct);
                await _transactions.MarkEventPublishedAsync(message.Id, ct);
            }
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // The withdrawal is already committed. The durable outbox keeps the
            // event pending so a later request/worker can safely retry delivery.
            return false;
        }
    }
}
