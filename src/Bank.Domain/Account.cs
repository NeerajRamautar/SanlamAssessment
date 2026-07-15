namespace Bank.Domain;

/// <summary>Aggregate holding the balance and invariants for one bank account.</summary>
public sealed class Account
{
    public long Id { get; }
    public decimal Balance { get; private set; }
    public string Currency { get; }
    public int Version { get; private set; }

    public Account(long id, decimal balance, string currency = "ZAR", int version = 0)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance));
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            throw new ArgumentException("Currency must be a three-letter ISO code.", nameof(currency));
        if (version < 0) throw new ArgumentOutOfRangeException(nameof(version));

        Id = id;
        Balance = balance;
        Currency = currency.Trim().ToUpperInvariant();
        Version = version;
    }

    /// <summary>Debits a positive amount while preventing an overdraw.</summary>
    public void Withdraw(decimal amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");
        if (Balance < amount) throw new InvalidOperationException("Insufficient funds.");
        Balance -= amount;
        Version++;
    }
}
