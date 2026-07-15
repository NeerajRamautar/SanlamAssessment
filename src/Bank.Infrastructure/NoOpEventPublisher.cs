using Bank.Application;
using Bank.Domain;
using Microsoft.Extensions.Logging;

namespace Bank.Infrastructure;

/// <summary>Local adapter that logs events without requiring AWS infrastructure.</summary>
public sealed class NoOpEventPublisher : IEventPublisher
{
    private readonly ILogger<NoOpEventPublisher> _logger;
    public NoOpEventPublisher(ILogger<NoOpEventPublisher> logger) => _logger = logger;

    public Task PublishAsync(WithdrawalEvent evt, CancellationToken ct)
    {
        _logger.LogInformation("Event (no-op) published: {Json}", evt.ToJson());
        return Task.CompletedTask;
    }
}
