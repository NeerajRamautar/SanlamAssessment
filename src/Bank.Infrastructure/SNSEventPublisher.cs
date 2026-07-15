using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Bank.Application;
using Bank.Domain;
using Microsoft.Extensions.Logging;

namespace Bank.Infrastructure;

/// <summary>Configuration supplied by environment/appsettings rather than source code.</summary>
public sealed record SnsPublisherOptions(string TopicArn);

/// <summary>AWS SNS adapter. AWS SDK credentials and region use its standard provider chain.</summary>
public sealed class SnsEventPublisher : IEventPublisher
{
    private readonly ILogger<SnsEventPublisher> _logger;
    private readonly IAmazonSimpleNotificationService _client;
    private readonly SnsPublisherOptions _options;

    public SnsEventPublisher(
        ILogger<SnsEventPublisher> logger,
        IAmazonSimpleNotificationService client,
        SnsPublisherOptions options)
    {
        _logger = logger;
        _client = client;
        _options = options;
    }

    public async Task PublishAsync(WithdrawalEvent evt, CancellationToken ct)
    {
        var response = await _client.PublishAsync(new PublishRequest
        {
            Message = evt.ToJson(),
            TopicArn = _options.TopicArn
        }, ct);
        _logger.LogInformation(
            "Published withdrawal event {EventId} as SNS message {MessageId}",
            evt.EventId,
            response.MessageId);
    }
}
