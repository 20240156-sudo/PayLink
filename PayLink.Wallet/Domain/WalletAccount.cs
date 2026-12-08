namespace PayLink.Wallet.Domain;

public class WalletAccount
{
    public decimal Available { get; private set; }
    public decimal Held { get; private set; }

    public void TopUp(decimal amount, string operationId)
    {
        Available += amount;
    }

    public void Hold(decimal amount, string operationId)
    {
        if (amount > Available)
            throw new InsufficientFundsException();

        Available -= amount;
        Held += amount;
    }
}