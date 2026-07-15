using Bank.Application;
using Bank.Domain;
using Bank.Infrastructure;
using Moq;
using Xunit;

namespace Bank.Tests;

public sealed class WithdrawalServiceTests
{
    [Fact]
    public async Task Withdraw_CommitsBalanceAuditAndEvent_WhenRequestIsValid()
    {
        var (service, store, publisher) = Create(balance: 500m);

        var response = await service.WithdrawAsync(new WithdrawalRequest(1, 100m, "zar", "request-1"));

        Assert.True(response.Success);
        Assert.Equal("withdrawal_succeeded", response.Code);
        Assert.Equal(400m, store.FindAccount(1)!.Balance);
        Assert.Single(store.Transactions);
        publisher.Verify(x => x.PublishAsync(It.IsAny<WithdrawalEvent>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Withdraw_DoesNotOverdraw_WhenConcurrentRequestsRace()
    {
        var (service, store, _) = Create(balance: 100m);

        var responses = await Task.WhenAll(
            service.WithdrawAsync(new WithdrawalRequest(1, 80m)),
            service.WithdrawAsync(new WithdrawalRequest(1, 80m)));

        Assert.Single(responses, x => x.Success);
        Assert.Single(responses, x => x.Code == "insufficient_funds");
        Assert.Equal(20m, store.FindAccount(1)!.Balance);
        Assert.Single(store.Transactions);
    }

    [Fact]
    public async Task Withdraw_ReturnsOriginalTransaction_WhenSameIdempotentRequestIsRepeated()
    {
        var (service, store, _) = Create(balance: 500m);
        var request = new WithdrawalRequest(1, 100m, "ZAR", "request-1");

        var first = await service.WithdrawAsync(request);
        var second = await service.WithdrawAsync(request);

        Assert.Equal("already_processed", second.Code);
        Assert.Equal(first.TransactionId, second.TransactionId);
        Assert.Equal(400m, store.FindAccount(1)!.Balance);
        Assert.Single(store.Transactions);
    }

    [Fact]
    public async Task Withdraw_RejectsReuseOfKeyForDifferentPayload()
    {
        var (service, store, _) = Create(balance: 500m);
        await service.WithdrawAsync(new WithdrawalRequest(1, 100m, "ZAR", "request-1"));

        var response = await service.WithdrawAsync(new WithdrawalRequest(1, 50m, "ZAR", "request-1"));

        Assert.Equal("idempotency_conflict", response.Code);
        Assert.Equal(400m, store.FindAccount(1)!.Balance);
        Assert.Single(store.Transactions);
    }

    [Theory]
    [InlineData(0, 1, "ZAR", "invalid_account_id")]
    [InlineData(1, 0, "ZAR", "invalid_amount")]
    [InlineData(1, 1, "ZA", "invalid_currency")]
    public async Task Withdraw_ValidatesInput(long accountId, decimal amount, string currency, string expectedCode)
    {
        var (service, store, _) = Create();

        var response = await service.WithdrawAsync(new WithdrawalRequest(accountId, amount, currency));

        Assert.Equal(expectedCode, response.Code);
        Assert.Empty(store.Transactions);
    }

    [Fact]
    public async Task Withdraw_RejectsCurrencyDifferentFromAccount()
    {
        var (service, store, _) = Create();

        var response = await service.WithdrawAsync(new WithdrawalRequest(1, 100m, "USD"));

        Assert.Equal("currency_mismatch", response.Code);
        Assert.Equal(500m, store.FindAccount(1)!.Balance);
    }

    [Fact]
    public async Task Withdraw_RemainsSuccessfulAndLeavesOutboxPending_WhenPublisherFails()
    {
        var publisher = new Mock<IEventPublisher>();
        publisher.Setup(x => x.PublishAsync(It.IsAny<WithdrawalEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SNS unavailable"));
        var store = new InMemoryBankRepository([new Account(1, 500m)]);
        var service = new WithdrawalService(store, store, publisher.Object);

        var response = await service.WithdrawAsync(new WithdrawalRequest(1, 100m));

        Assert.True(response.Success);
        Assert.True(response.EventPending);
        Assert.Equal(400m, store.FindAccount(1)!.Balance);
        Assert.Single(await store.GetPendingEventsAsync(default));
    }

    private static (WithdrawalService Service, InMemoryBankRepository Store, Mock<IEventPublisher> Publisher)
        Create(decimal balance = 500m)
    {
        var store = new InMemoryBankRepository([new Account(1, balance)]);
        var publisher = new Mock<IEventPublisher>();
        var service = new WithdrawalService(store, store, publisher.Object);
        return (service, store, publisher);
    }
}
