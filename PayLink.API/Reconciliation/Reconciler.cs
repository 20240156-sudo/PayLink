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
    DuplicateInFile,
    DuplicateInPayLink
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
        IReadOnlyList<PaymentRecord> records,
        IReadOnlyList<SettlementLine> settled)
    {
        var differences = new List<Difference>();

        var duplicateReferences = records
            .GroupBy(record => record.Reference, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var reference in duplicateReferences)
        {
            differences.Add(new Difference(
                reference,
                DifferenceType.DuplicateInPayLink,
                "PayLink contains more than one payment with this reference."));
        }

        var ours = records
            .GroupBy(record => record.Reference, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(),
                StringComparer.OrdinalIgnoreCase);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in settled)
        {
            void Add(DifferenceType type, string details) =>
                differences.Add(new Difference(line.Reference, type, details));

            if (!seen.Add(line.Reference))
            {
                Add(DifferenceType.DuplicateInFile, "Listed more than once by the biller.");
                continue;
            }

            if (duplicateReferences.Contains(line.Reference))
            {
                Add(DifferenceType.DuplicateInPayLink, "The matching PayLink reference is duplicated.");
                continue;
            }

            if (!ours.TryGetValue(line.Reference, out var record))
            {
                Add(DifferenceType.MissingInPayLink, "The biller has a payment that PayLink does not.");
                continue;
            }

            if (record.Status != RecordStatus.Completed)
                Add(DifferenceType.StatusMismatch, $"PayLink status is {record.Status}; the biller received it.");

            if (record.Amount != line.Amount)
                Add(DifferenceType.AmountMismatch,
                    string.Create(CultureInfo.InvariantCulture, $"PayLink {record.Amount}, biller {line.Amount}."));
        }

        differences.AddRange(records
            .Where(record =>
                record.Status == RecordStatus.Completed &&
                !seen.Contains(record.Reference) &&
                !duplicateReferences.Contains(record.Reference))
            .Select(record => new Difference(
                record.Reference,
                DifferenceType.MissingAtBiller,
                "Completed here, not in the file.")));

        return differences;
    }
}
