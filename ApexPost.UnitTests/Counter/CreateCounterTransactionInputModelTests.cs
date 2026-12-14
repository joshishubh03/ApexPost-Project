using System.ComponentModel.DataAnnotations;
using ApexPost.Domain.Enums;
using ApexPost.Web.Models;

namespace ApexPost.UnitTests.Counter;

/// <summary>
/// Week 6 A1: characterisation tests for <see cref="CreateCounterTransactionInputModel.Validate"/>. They pass on the
/// original single-method version and on the refactored rule groups: each case pins the exact messages, member
/// names and order the counter screen shows, so the cognitive-complexity refactor cannot change behaviour unnoticed.
/// </summary>
public sealed class CreateCounterTransactionInputModelTests
{
    private static readonly Guid RateId = Guid.Parse("60000000-0000-0000-0000-000000000001");

    [Fact]
    public void A_plain_retail_sale_has_no_errors()
    {
        var model = Sale();

        Assert.Equal(string.Empty, Describe(model));
    }

    [Fact]
    public void A_negative_quantity_is_rejected()
    {
        var model = Sale();
        model.Quantities[Guid.NewGuid()] = -1;

        Assert.Equal("Product quantities cannot be negative. [Quantities]", Describe(model));
    }

    [Fact]
    public void A_money_order_needs_two_decimals_and_both_parties()
    {
        var model = Sale();
        model.MoneyOrderAmount = 10.005m;

        Assert.Equal(
            Lines(
                "Money order amounts must use no more than two decimal places. [MoneyOrderAmount]",
                "Enter both the money order sender and recipient. [MoneyOrderSenderName,MoneyOrderRecipientName]"),
            Describe(model));
    }

    [Fact]
    public void Money_order_details_without_an_amount_are_rejected_in_order()
    {
        var model = Sale();
        model.MoneyOrderSenderName = "Ira Fictional";
        model.MoneyOrderDocumentIdentifier = "DOC-0001";

        Assert.Equal(
            Lines(
                "Enter a money order amount or clear the money order details. [MoneyOrderAmount]",
                "Select an identity document type for its identifier. [MoneyOrderDocumentType,MoneyOrderDocumentIdentifier]"),
            Describe(model));
    }

    [Fact]
    public void A_complete_money_order_has_no_errors()
    {
        var model = Sale();
        model.MoneyOrderAmount = 500m;
        model.MoneyOrderSenderName = "Ira Fictional";
        model.MoneyOrderRecipientName = "Dev Sample";

        Assert.Equal(string.Empty, Describe(model));
    }

    [Fact]
    public void A_selected_shipping_service_needs_type_weight_and_address()
    {
        var model = Sale();
        model.ShippingRateId = RateId;

        Assert.Equal(
            Lines(
                "Select a shipment type. [ShipmentType]",
                "Enter a weight for the selected shipping service. [ShippingWeightKilograms]",
                "Enter the recipient and destination address for the selected shipping service. [ShippingRecipientName,ShippingAddress]"),
            Describe(model));
    }

    [Fact]
    public void A_parcel_needs_a_positive_weight_and_all_dimensions()
    {
        var model = Shipment(ShipmentType.Parcel, weight: 0m);

        Assert.Equal(
            Lines(
                "Shipment weight must be positive and use no more than two decimal places. [ShippingWeightKilograms]",
                "Enter all parcel dimensions for a parcel shipment. [ParcelLengthCentimeters,ParcelWidthCentimeters,ParcelHeightCentimeters]"),
            Describe(model));
    }

    [Fact]
    public void A_letter_cannot_have_parcel_dimensions()
    {
        var model = Shipment(ShipmentType.Letter, weight: 0.25m);
        model.ParcelLengthCentimeters = 10m;

        Assert.Equal(
            "Letters do not have parcel dimensions. [ParcelLengthCentimeters,ParcelWidthCentimeters,ParcelHeightCentimeters]",
            Describe(model));
    }

    [Fact]
    public void A_complete_parcel_has_no_errors()
    {
        var model = Shipment(ShipmentType.Parcel, weight: 1.5m);
        model.ParcelLengthCentimeters = 10m;
        model.ParcelWidthCentimeters = 20m;
        model.ParcelHeightCentimeters = 30.25m;

        Assert.Equal(string.Empty, Describe(model));
    }

    [Fact]
    public void Shipment_details_without_a_shipping_service_are_rejected_in_order()
    {
        var model = Sale();
        model.ShipmentType = ShipmentType.Letter;
        model.ShippingWeightKilograms = -1m;
        model.ParcelLengthCentimeters = 5m;

        Assert.Equal(
            Lines(
                "Shipment weight must be positive and use no more than two decimal places. [ShippingWeightKilograms]",
                "Letters do not have parcel dimensions. [ParcelLengthCentimeters,ParcelWidthCentimeters,ParcelHeightCentimeters]",
                "Select a shipping service or clear the shipment type. [ShipmentType]",
                "Select a shipping service or clear the shipment details. [ShippingRateId,ShippingRecipientName,ShippingAddress]"),
            Describe(model));
    }

    [Fact]
    public void Each_invalid_dimension_is_reported_against_its_own_field()
    {
        var model = Sale();
        model.ParcelLengthCentimeters = 0m;
        model.ParcelWidthCentimeters = 1.234m;
        model.ParcelHeightCentimeters = 3m;

        Assert.Equal(
            Lines(
                "Select a shipping service or clear the shipment details. [ShippingRateId,ShippingRecipientName,ShippingAddress]",
                "Parcel dimensions must be positive and use no more than two decimal places. [ParcelLengthCentimeters]",
                "Parcel dimensions must be positive and use no more than two decimal places. [ParcelWidthCentimeters]"),
            Describe(model));
    }

    private static CreateCounterTransactionInputModel Sale() => new()
    {
        BranchId = Guid.Parse("20000000-0000-0000-0000-000000000001"),
        TerminalId = Guid.Parse("30000000-0000-0000-0000-000000000001"),
        PaymentMethod = PaymentMethod.Cash
    };

    private static CreateCounterTransactionInputModel Shipment(ShipmentType type, decimal weight)
    {
        var model = Sale();
        model.ShippingRateId = RateId;
        model.ShipmentType = type;
        model.ShippingWeightKilograms = weight;
        model.ShippingRecipientName = "Asha Example";
        model.ShippingAddress = "12 Sample Street, Test Town";
        return model;
    }

    private static string Describe(CreateCounterTransactionInputModel model) =>
        string.Join(Environment.NewLine, model.Validate(new ValidationContext(model))
            .Select(result => $"{result.ErrorMessage} [{string.Join(',', result.MemberNames)}]"));

    private static string Lines(params ReadOnlySpan<string> lines) => string.Join(Environment.NewLine, lines);
}
