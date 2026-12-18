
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

    [Fact]
    public void Full_Constructor_Should_Validate_And_Store_All_Properties()
    {
        var customerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();

        var payment = new Payment(
            customerId, serviceId, " electroco ", 100.50m, 2.50m, 103.00m, "EGP", paymentId);

        Assert.Equal(paymentId, payment.Id);
        Assert.Equal(customerId, payment.CustomerId);
        Assert.Equal(serviceId, payment.ServiceId);
        Assert.Equal("ELECTROCO", payment.BillerCode);
        Assert.Equal(100.50m, payment.Amount);
        Assert.Equal(2.50m, payment.FeeAmount);
        Assert.Equal(103.00m, payment.TotalAmount);
        Assert.Equal("EGP", payment.Currency);
        Assert.Equal(PaymentStatus.Initiated, payment.Status);

        payment.SetBillerReference("  REF-001  ");
        Assert.Equal("REF-001", payment.BillerReference);
        payment.SetBillerReference("   ");
        Assert.Null(payment.BillerReference);
    }

    [Fact]
    public void Full_Constructor_Should_Reject_Invalid_Inputs()
    {
        Assert.Throws<ArgumentException>(() =>
            new Payment(Guid.Empty, Guid.NewGuid(), "ELECTROCO", 10m, 2m, 12m, "EGP"));
        Assert.Throws<ArgumentException>(() =>
            new Payment(Guid.NewGuid(), Guid.Empty, "ELECTROCO", 10m, 2m, 12m, "EGP"));
        Assert.Throws<ArgumentException>(() =>
            new Payment(Guid.NewGuid(), Guid.NewGuid(), " ", 10m, 2m, 12m, "EGP"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Payment(Guid.NewGuid(), Guid.NewGuid(), "ELECTROCO", 10m, -1m, 9m, "EGP"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Payment(Guid.NewGuid(), Guid.NewGuid(), "ELECTROCO", 10m, 2m, 15m, "EGP"));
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

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Unknown)]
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

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Unknown)]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Refunded)]
    public void FundsHeld_Should_Reject_Invalid_Transition(PaymentStatus targetStatus)
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.FundsHeld, payment.Status);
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
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Refunded)]
    public void SentToBiller_Should_Reject_Invalid_Transition(PaymentStatus targetStatus)
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.SentToBiller, payment.Status);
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

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.Unknown)]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Refunded)]
    public void Unknown_Should_Reject_Invalid_Transitions(PaymentStatus targetStatus)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.Unknown, payment.Status);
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

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Unknown)]
    [InlineData(PaymentStatus.Rejected)]
    public void Failed_Should_Reject_Invalid_Transition(PaymentStatus targetStatus)
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Failed);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.Failed, payment.Status);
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
    public void Completed_Should_Not_Allow_Another_Transition(PaymentStatus targetStatus)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Completed);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.Completed, payment.Status);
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
    public void Rejected_Should_Not_Allow_Another_Transition(PaymentStatus targetStatus)
    {
        var payment = new Payment(200m, "EGP");

        payment.TransitionTo(PaymentStatus.Rejected);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.Rejected, payment.Status);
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
    public void Refunded_Should_Not_Allow_Another_Transition(PaymentStatus targetStatus)
    {
        var payment = new Payment(100m, "EGP");
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Failed);
        payment.TransitionTo(PaymentStatus.Refunded);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(targetStatus));
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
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
