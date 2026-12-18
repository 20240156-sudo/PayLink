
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

    [Fact]
    public void Payment_Should_Reject_Whitespace_Currency()
    {
        Assert.Throws<ArgumentException>(
            () => new Payment(100m, "   "));
    }

    [Theory]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Unknown)]
    public void Initiated_Should_Allow_Valid_Transitions(
        PaymentStatus targetStatus)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(targetStatus);

        Assert.Equal(targetStatus, payment.Status);
    }

    [Theory]
    [InlineData(PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    public void Initiated_Should_Reject_Invalid_Transitions(
        PaymentStatus targetStatus)
    {
        var payment = new Payment(100m, "EGP");

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));

        Assert.Equal(PaymentStatus.Initiated, payment.Status);
    }

    [Fact]
    public void FundsHeld_Should_Transition_To_SentToBiller()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);

        Assert.Equal(PaymentStatus.SentToBiller, payment.Status);
    }

    [Fact]
    public void FundsHeld_Should_Reject_Invalid_Transition()
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.Completed));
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

    [Fact]
    public void SentToBiller_Should_Reject_Invalid_Transition()
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.Refunded));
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


    public void Unknown_Should_Allow_Refunded_When_Release_Is_Confirmed()
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);
        payment.TransitionTo(PaymentStatus.Refunded);

        Assert.Equal(PaymentStatus.Refunded, payment.Status);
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
    public void Failed_Should_Reject_Invalid_Transition()
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Failed);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.Completed));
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
    public void Refunded_Should_Not_Allow_Another_Transition()
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Failed);
        payment.TransitionTo(PaymentStatus.Refunded);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(PaymentStatus.Completed));
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Unknown)]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Refunded)]
    public void Restore_Should_Preserve_Payment_Data_And_Status(
        PaymentStatus status)
    {
        var id = Guid.NewGuid();
        var createdAt = DateTime.UtcNow.AddDays(-1);

        var payment = Payment.Restore(
            id, 250m, "EGP", createdAt, status);

        Assert.Equal(id, payment.Id);
        Assert.Equal(250m, payment.Amount);
        Assert.Equal("EGP", payment.Currency);
        Assert.Equal(createdAt, payment.CreatedAt);
        Assert.Equal(status, payment.Status);
    }

    [Fact]
    public void Restore_Should_Reject_Empty_Id()
    {
        Assert.Throws<ArgumentException>(() =>
            Payment.Restore(
                Guid.Empty, 100m, "EGP",
                DateTime.UtcNow, PaymentStatus.Initiated));
    }

    [Fact]
    public void Restore_Should_Reject_NonPositive_Amount()
    {
        Assert.Throws<ArgumentException>(() =>
            Payment.Restore(
                Guid.NewGuid(), 0m, "EGP",
                DateTime.UtcNow, PaymentStatus.Initiated));
    }

    [Fact]
    public void Restore_Should_Reject_Empty_Currency()
    {
        Assert.Throws<ArgumentException>(() =>
            Payment.Restore(
                Guid.NewGuid(), 100m, "",
                DateTime.UtcNow, PaymentStatus.Initiated));
    }

    [Fact]
    public void Restore_Should_Reject_Invalid_Status()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Payment.Restore(
                Guid.NewGuid(), 100m, "EGP",
                DateTime.UtcNow, (PaymentStatus)999));
    }
}
