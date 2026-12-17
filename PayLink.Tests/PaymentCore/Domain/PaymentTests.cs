using PayLink.API.PaymentCore.Domain;

namespace PayLink.Tests.PaymentCore.Domain;

public class PaymentTests
{
    [Fact]
    public void New_Payment_Should_Have_Initiated_Status()
    {
        var payment = new Payment(200m, "EGP");

        Assert.Equal(PaymentStatus.Initiated, payment.Status);
    }

    [Fact]
    public void New_Payment_Should_Have_Valid_Id()
    {
        var payment = new Payment(200m, "EGP");

        Assert.NotEqual(Guid.Empty, payment.Id);
    }

    [Fact]
    public void New_Payment_Should_Store_Amount_And_Currency()
    {
        var payment = new Payment(200m, "EGP");

        Assert.Equal(200m, payment.Amount);
        Assert.Equal("EGP", payment.Currency);
    }

    [Fact]
    public void Payment_Should_Reject_Zero_Amount()
    {
        Assert.Throws<ArgumentException>(
            () => new Payment(0m, "EGP"));
    }

    [Fact]
    public void Payment_Should_Reject_Negative_Amount()
    {
        Assert.Throws<ArgumentException>(
            () => new Payment(-100m, "EGP"));
    }

    [Fact]
    public void Payment_Should_Reject_Empty_Currency()
    {
        Assert.Throws<ArgumentException>(
            () => new Payment(100m, ""));
    }

    [Theory]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.Rejected)]
    public void Initiated_Should_Allow_Valid_Transitions(
        PaymentStatus targetStatus)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(targetStatus);

        Assert.Equal(targetStatus, payment.Status);
    }

    [Fact]
    public void FundsHeld_Should_Transition_To_SentToBiller()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);

        Assert.Equal(PaymentStatus.SentToBiller, payment.Status);
    }

    [Theory]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Unknown)]
    public void SentToBiller_Should_Allow_Valid_Results(
        PaymentStatus result)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(result);

        Assert.Equal(result, payment.Status);
    }

    [Theory]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    public void Unknown_Should_Allow_Late_Biller_Result(
        PaymentStatus result)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);
        payment.TransitionTo(result);

        Assert.Equal(result, payment.Status);
    }

    [Fact]
    public void Failed_Should_Allow_Refunded()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Failed);
        payment.TransitionTo(PaymentStatus.Refunded);

        Assert.Equal(PaymentStatus.Refunded, payment.Status);
    }

    [Fact]
    public void Completed_Should_Not_Allow_Another_Transition()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Completed);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.Failed));
    }

    [Fact]
    public void Rejected_Should_Not_Allow_Another_Transition()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.Rejected);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.FundsHeld));
    }

    [Fact]
    public void Unknown_Should_Not_Allow_Refund_Directly()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.Refunded));
    }
}
