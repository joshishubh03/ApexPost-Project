using System.ComponentModel.DataAnnotations;
using ApexPost.Web.Models;

namespace ApexPost.UnitTests.Counter;

/// <summary>
/// Week 6 A1 regression tests for Sonar S6964 (under-posting). With a non-nullable Guid, [Required] always passed and
/// a form without the id bound Guid.Empty. These tests failed on that version and pass now that the ids are Guid?.
/// </summary>
public sealed class UnderPostingTests
{
    [Fact]
    public void A_refund_without_a_money_order_id_is_invalid()
    {
        var model = new RefundMoneyOrderInputModel { Reason = "Customer request" };

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RefundMoneyOrderInputModel.MoneyOrderId)));
    }

    [Fact]
    public void A_refund_with_a_money_order_id_and_reason_is_valid()
    {
        var model = new RefundMoneyOrderInputModel { MoneyOrderId = Guid.NewGuid(), Reason = "Customer request" };

        Assert.Empty(Validate(model));
    }

    [Fact]
    public void A_reversal_without_a_transaction_id_is_invalid()
    {
        var model = new ReverseCounterTransactionInputModel { Reason = "Keyed twice", IsRefund = false };

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(ReverseCounterTransactionInputModel.TransactionId)));
    }

    [Fact]
    public void A_reversal_with_a_transaction_id_and_reason_is_valid()
    {
        var model = new ReverseCounterTransactionInputModel { TransactionId = Guid.NewGuid(), Reason = "Keyed twice" };

        Assert.Empty(Validate(model));
    }

    private static List<ValidationResult> Validate(object model)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);
        return errors;
    }
}
