using Bank.Domain;

namespace Bank.Application;

/// <summary>Provides access to the durable event outbox created with a withdrawal.</summary>
public interface ITransactionRepository
{
    Task<IReadOnlyCollection<OutboxMessage>> GetPendingEventsAsync(CancellationToken ct);
    Task MarkEventPublishedAsync(Guid eventId, CancellationToken ct);
}
