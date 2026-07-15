using Bank.Application;
using Bank.Domain;

namespace Bank.Infrastructure;

/// <summary>
/// Thread-safe demonstration store. A single lock models the database transaction
/// that a production adapter must implement with a conditional balance update,
/// unique idempotency constraint, audit insert, and outbox insert.
/// </summary>
public sealed class InMemoryBankRepository : IAccountRepository, ITransactionRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<long, Account> _accounts;
    private readonly Dictionary<string, Transaction> _idempotency = new(StringComparer.Ordinal);
    private readonly List<Transaction> _transactions = [];
    private readonly Dictionary<Guid, OutboxMessage> _outbox = [];

    public InMemoryBankRepository(IEnumerable<Account>? seed = null)
    {
        _accounts = (seed ?? []).ToDictionary(
            account => account.Id,
            account => new Account(account.Id, account.Balance, account.Currency, account.Version));
    }

    public Task<WithdrawalResult> WithdrawAsync(
        long accountId,
        decimal amount,
        string currency,
        string? idempotencyKey,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (idempotencyKey is not null && _idempotency.TryGetValue(idempotencyKey, out var existing))
            {
                var sameRequest = existing.AccountId == accountId
                    && existing.Amount == amount
                    && existing.Currency == currency;
                return Task.FromResult(new WithdrawalResult(
                    sameRequest ? WithdrawalStatus.AlreadyProcessed : WithdrawalStatus.IdempotencyConflict,
                    sameRequest ? existing.Id : null));
            }

            if (!_accounts.TryGetValue(accountId, out var account))
                return Task.FromResult(new WithdrawalResult(WithdrawalStatus.AccountNotFound));
            if (!StringComparer.OrdinalIgnoreCase.Equals(account.Currency, currency))
                return Task.FromResult(new WithdrawalResult(WithdrawalStatus.CurrencyMismatch));
            if (account.Balance < amount)
                return Task.FromResult(new WithdrawalResult(WithdrawalStatus.InsufficientFunds));

            account.Withdraw(amount);
            var transaction = new Transaction(
                Guid.NewGuid(), accountId, amount, account.Currency,
                TransactionType.Withdrawal, DateTimeOffset.UtcNow, idempotencyKey);
            var eventId = Guid.NewGuid();
            var withdrawalEvent = new WithdrawalEvent(
                eventId, transaction.Id, accountId, amount, account.Currency,
                "SUCCESSFUL", transaction.OccurredAt, idempotencyKey);

            _transactions.Add(transaction);
            _outbox.Add(eventId, new OutboxMessage(eventId, withdrawalEvent));
            if (idempotencyKey is not null)
                _idempotency.Add(idempotencyKey, transaction);

            return Task.FromResult(new WithdrawalResult(WithdrawalStatus.Succeeded, transaction.Id));
        }
    }

    public Task<IReadOnlyCollection<OutboxMessage>> GetPendingEventsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            IReadOnlyCollection<OutboxMessage> result = _outbox.Values
                .Where(message => !message.Published)
                .ToArray();
            return Task.FromResult(result);
        }
    }

    public Task MarkEventPublishedAsync(Guid eventId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_outbox.TryGetValue(eventId, out var message))
                _outbox[eventId] = message with { Published = true };
            return Task.CompletedTask;
        }
    }

    /// <summary>Returns a detached snapshot for tests and diagnostics.</summary>
    public Account? FindAccount(long accountId)
    {
        lock (_gate)
        {
            return _accounts.TryGetValue(accountId, out var account)
                ? new Account(account.Id, account.Balance, account.Currency, account.Version)
                : null;
        }
    }

    /// <summary>Returns immutable transaction snapshots for tests and diagnostics.</summary>
    public IReadOnlyCollection<Transaction> Transactions
    {
        get { lock (_gate) return _transactions.ToArray(); }
    }
}
