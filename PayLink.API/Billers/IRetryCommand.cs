namespace PayLink.API.Billers;

// Command pattern: "ask the biller again" is an object that can be scheduled and run later.
public interface IRetryCommand
{
    string PaymentReference { get; }
    // true = the biller gave a FINAL answer (confirmed/refused); false = still unknown.
    Task<bool> ExecuteAsync(CancellationToken ct = default);
}
