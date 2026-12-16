using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class RetryTests
{
    private sealed class FakeCommand : IRetryCommand
    {
        private readonly Queue<bool> _answers;
        public FakeCommand(params bool[] answers) => _answers = new Queue<bool>(answers);
        public string PaymentReference => "PAY-1";
        public int Calls { get; private set; }
        public Task<bool> ExecuteAsync(CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(_answers.Dequeue());
        }
    }

    private static readonly TimeSpan[] Offsets = { TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15) };

    private static UnknownPaymentRetryRunner Runner(List<TimeSpan> waits) =>
        new(Offsets, (d, _) => { waits.Add(d); return Task.CompletedTask; });

    [Fact]
    public async Task NeverResolved_RunsThreeTimes_ThenWaitsForReconciliation()
    {
        var waits = new List<TimeSpan>();
        var command = new FakeCommand(false, false, false);

        var outcome = await Runner(waits).RunAsync(command);

        Assert.Equal(RetryOutcome.WaitForReconciliation, outcome);
        Assert.Equal(3, command.Calls);
        // 1, 5 and 15 minutes counted from entering Unknown = waits of 1, 4 and 10 minutes.
        Assert.Equal(new[] { TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(10) }, waits);
    }

    [Fact]
    public async Task StopsAsSoonAsBillerGivesFinalAnswer()
    {
        var waits = new List<TimeSpan>();
        var command = new FakeCommand(false, true);

        var outcome = await Runner(waits).RunAsync(command);

        Assert.Equal(RetryOutcome.Resolved, outcome);
        Assert.Equal(2, command.Calls);
        Assert.Equal(2, waits.Count);
    }

    [Fact]
    public async Task RequeryCommand_WhenBillerConfirms_TellsSinkAndReturnsTrue()
    {
        var sink = new RecordingSink();
        var factory = new BillerAdapterFactory(new[] { new FakeAdapter("ELECTROCO", new BillerResult(BillerResultStatus.Confirmed)) });

        var resolved = await new RequeryBillerCommand("ELECTROCO", "PAY-1", factory, sink).ExecuteAsync();

        Assert.True(resolved);
        Assert.Single(sink.Received);
    }

    [Theory]
    [InlineData(BillerResultStatus.Timeout)]
    [InlineData(BillerResultStatus.Accepted)]
    public async Task RequeryCommand_WhenStillUnknown_DoesNotTouchSink(BillerResultStatus status)
    {
        var sink = new RecordingSink();
        var factory = new BillerAdapterFactory(new[] { new FakeAdapter("ELECTROCO", new BillerResult(status)) });

        var resolved = await new RequeryBillerCommand("ELECTROCO", "PAY-1", factory, sink).ExecuteAsync();

        Assert.False(resolved);
        Assert.Empty(sink.Received);
    }
}
