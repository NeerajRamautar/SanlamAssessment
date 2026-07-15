using Bank.Application;
using Bank.Domain;
using Bank.Infrastructure;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddSingleton(new InMemoryBankRepository([
    new Account(1, balance: 1000m),
    new Account(2, balance: 50m)
]));
builder.Services.AddSingleton<IAccountRepository>(sp => sp.GetRequiredService<InMemoryBankRepository>());
builder.Services.AddSingleton<ITransactionRepository>(sp => sp.GetRequiredService<InMemoryBankRepository>());
builder.Services.AddSingleton<IEventPublisher, NoOpEventPublisher>();
builder.Services.AddScoped<WithdrawalService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapPost("/bank/withdraw", async (
    [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
    [FromBody] WithdrawDto dto,
    WithdrawalService service,
    CancellationToken ct) =>
{
    var response = await service.WithdrawAsync(
        new WithdrawalRequest(dto.AccountId, dto.Amount, dto.Currency ?? "ZAR", idempotencyKey), ct);

    return response.Code switch
    {
        "withdrawal_succeeded" or "already_processed" => Results.Ok(response),
        "account_not_found" => Results.NotFound(response),
        "idempotency_conflict" => Results.Conflict(response),
        _ => Results.UnprocessableEntity(response)
    };
})
.WithName("Withdraw")
.WithSummary("Atomically withdraws funds and queues a withdrawal event")
.Produces<WithdrawalResponse>(StatusCodes.Status200OK)
.Produces<WithdrawalResponse>(StatusCodes.Status404NotFound)
.Produces<WithdrawalResponse>(StatusCodes.Status409Conflict)
.Produces<WithdrawalResponse>(StatusCodes.Status422UnprocessableEntity);

app.Run();

/// <summary>HTTP request body. The idempotency key is intentionally supplied as a header.</summary>
public sealed record WithdrawDto(long AccountId, decimal Amount, string? Currency = "ZAR");
