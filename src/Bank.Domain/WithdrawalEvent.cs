using System.Text.Json;

namespace Bank.Domain;

/// <summary>Integration event emitted after a withdrawal is durably committed.</summary>
public sealed record WithdrawalEvent(
    Guid EventId,
    Guid TransactionId,
    long AccountId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset OccurredAt,
    string? IdempotencyKey = null)
{
    /// <summary>Serializes with System.Text.Json, avoiding unsafe hand-built JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this);
}
