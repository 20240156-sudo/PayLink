using System.Globalization;
using System.Text.Json.Serialization;

namespace PayLink.API.Reconciliation;

public enum RecordStatus { Completed, Failed, Refunded, Unknown }

public sealed record PaymentRecord(string Reference, decimal Amount, RecordStatus Status);

public sealed record SettlementLine(string Reference, decimal Amount);

[JsonConverter(typeof(JsonStringEnumConverter<DifferenceType>))]
public enum DifferenceType
{
    MissingInPayLink,
    MissingAtBiller,
    AmountMismatch,
    StatusMismatch,
    DuplicateInFile
}

public sealed record Difference(string Reference, DifferenceType Type, string Details);

// Proposed contract: Part A implements it. It must return one biller's payments for one day.
public interface IPaymentRecordSource
{
    Task<IReadOnlyList<PaymentRecord>> GetAsync(string billerCode, DateOnly day, CancellationToken ct = default);
}

public static class SettlementFile
{
    // Assumed format: header "reference,amount", then one payment per line.
    public static IReadOnlyList<SettlementLine> Parse(string csv)
    {
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0 || lines[0] != "reference,amount")
            throw new FormatException("Expected header 'reference,amount'.");

        return lines.Skip(1).Select(line =>
        {
            var parts = line.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || parts[0].Length == 0
                || !decimal.TryParse(parts[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
                throw new FormatException($"Bad settlement line: '{line}'.");
            return new SettlementLine(parts[0], amount);
        }).ToList();
    }
}

// Reports differences only. It never changes a payment or moves money.
public static class Reconciler
{
    public static IReadOnlyList<Difference> Compare(
        IReadOnlyList<PaymentRecord> records, IReadOnlyList<SettlementLine> settled)
    {
        var differences = new List<Difference>();
        var ours = records.ToDictionary(r => r.Reference);
        var seen = new HashSet<string>();

        foreach (var line in settled)
        {
            void Add(DifferenceType type, string details) =>
                differences.Add(new Difference(line.Reference, type, details));

            if (!seen.Add(line.Reference))
            {
                Add(DifferenceType.DuplicateInFile, "Listed more than once by the biller.");
                continue;
            }

            if (!ours.TryGetValue(line.Reference, out var record))
            {
                Add(DifferenceType.MissingInPayLink, "The biller has a payment that PayLink does not.");
                continue;
            }

            // Hard case 7: e.g. Failed in PayLink but received by the biller.
            if (record.Status != RecordStatus.Completed)
                Add(DifferenceType.StatusMismatch, $"PayLink status is {record.Status}; the biller received it.");

            if (record.Amount != line.Amount)
                Add(DifferenceType.AmountMismatch,
                    string.Create(CultureInfo.InvariantCulture, $"PayLink {record.Amount}, biller {line.Amount}."));
        }

        differences.AddRange(records
            .Where(r => r.Status == RecordStatus.Completed && !seen.Contains(r.Reference))
            .Select(r => new Difference(r.Reference, DifferenceType.MissingAtBiller, "Completed here, not in the file.")));

        return differences;
    }
}
