using Bank.Domain;

namespace Bank.Application;

public interface IEventPublisher
{
    /// <summary>Publishes one committed withdrawal event. Failures are retryable via the outbox.</summary>
    Task PublishAsync(WithdrawalEvent evt, CancellationToken ct);
}
