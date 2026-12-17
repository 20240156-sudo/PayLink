using Microsoft.Extensions.Logging.Abstractions;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class TopUpNetCallbackHandlerTests
{
    private static (TopUpNetCallbackHandler Handler, RecordingSink Sink) Create(bool referenceExists = true)
    {
        var sink = new RecordingSink();
        var handler = new TopUpNetCallbackHandler(
            new FixedLookup(referenceExists), new InMemoryBillerCallbackLog(), sink,
            NullLogger<TopUpNetCallbackHandler>.Instance);
        return (handler, sink);
    }

    private static TopUpNetCallback Callback(string? status, string reference = "PAY-3") => new(reference, status, "TN-1");

    // Hard case 6: TopUpNet calls the callback twice with "success".
    [Fact]
    public async Task DuplicateSuccessCallback_CompletesOnce_AndSecondIsIgnored()
    {
        var (handler, sink) = Create();

        var first = await handler.HandleAsync(Callback("success"));
        var second = await handler.HandleAsync(Callback("success"));

        Assert.Equal(CallbackOutcome.Processed, first);
        Assert.Equal(CallbackOutcome.IgnoredDuplicate, second);
        Assert.Single(sink.Received);
        Assert.Equal(BillerResultStatus.Confirmed, sink.Received[0].Result.Status);
    }

    [Fact]
    public async Task FailedCallback_ReportsRefused()
    {
        var (handler, sink) = Create();

        await handler.HandleAsync(Callback("failed"));

        Assert.Equal(BillerResultStatus.Refused, sink.Received[0].Result.Status);
    }

    [Fact]
    public async Task ConflictingSecondCallback_IsFlaggedAndDoesNotChangeOutcome()
    {
        var (handler, sink) = Create();

        await handler.HandleAsync(Callback("success"));
        var second = await handler.HandleAsync(Callback("failed"));

        Assert.Equal(CallbackOutcome.Conflict, second);
        Assert.Single(sink.Received);
    }

    [Fact]
    public async Task UnknownReference_IsRejected()
    {
        var (handler, sink) = Create(referenceExists: false);

        var outcome = await handler.HandleAsync(Callback("success"));

        Assert.Equal(CallbackOutcome.UnknownReference, outcome);
        Assert.Empty(sink.Received);
    }

    [Theory]
    [InlineData("maybe")]
    [InlineData("")]
    [InlineData(null)]
    public async Task InvalidStatus_IsRejected(string? status)
    {
        var (handler, sink) = Create();

        var outcome = await handler.HandleAsync(Callback(status));

        Assert.Equal(CallbackOutcome.Invalid, outcome);
        Assert.Empty(sink.Received);
    }

    [Fact]
    public async Task ConcurrentIdenticalCallbacks_ProcessExactlyOnce()
    {
        var (handler, sink) = Create();

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => handler.HandleAsync(Callback("success"))));

        Assert.Equal(1, outcomes.Count(o => o == CallbackOutcome.Processed));
        Assert.Single(sink.Received);
    }
}
