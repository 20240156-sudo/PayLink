using System.Collections.Concurrent;

// Lets you tell each mock biller how to behave: POST /control/{biller}/{mode}
//   electroco: normal | refuse | slow (answers after 12 s) | silent (never answers)
//   aquaco:    normal | refuse | silent
//   topupnet:  normal | refuse (callback says failed) | duplicate (callback sent twice) | silent (no callback)
public static class MockModes
{
    private static readonly ConcurrentDictionary<string, string> Modes = new(StringComparer.OrdinalIgnoreCase);

    public static string Get(string biller) => Modes.TryGetValue(biller, out var mode) ? mode : "normal";
    public static void Set(string biller, string mode) => Modes[biller] = mode.ToLowerInvariant();
    public static Dictionary<string, string> Snapshot() =>
        new[] { "electroco", "aquaco", "topupnet" }.ToDictionary(b => b, Get);
}
