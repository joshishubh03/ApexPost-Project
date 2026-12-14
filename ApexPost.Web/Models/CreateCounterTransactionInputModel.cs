using System.ComponentModel.DataAnnotations;
using ApexPost.Application.Validation;
using ApexPost.Domain.Enums;

namespace ApexPost.Web.Models;

public sealed class CreateCounterTransactionInputModel : IValidatableObject
{
    [Required]
    public Guid? BranchId { get; set; }

    [Required]
    public Guid? TerminalId { get; set; }

    [CurrencyAmount(allowNull: true)]
    [Range(typeof(decimal), "0.01", "10000000")]
    public decimal? MoneyOrderAmount { get; set; }

    [StringLength(100)]
    public string? MoneyOrderSenderName { get; set; }

    [StringLength(100)]
    public string? MoneyOrderRecipientName { get; set; }

    [EnumDataType(typeof(IdentityDocumentType))]
    public IdentityDocumentType? MoneyOrderDocumentType { get; set; }

    [StringLength(40)]
    public string? MoneyOrderDocumentIdentifier { get; set; }

    public Dictionary<Guid, int> Quantities { get; set; } = [];

    [EnumDataType(typeof(PaymentMethod))]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    public Guid? ShippingRateId { get; set; }

    [EnumDataType(typeof(ShipmentType))]
    public ShipmentType? ShipmentType { get; set; }

    public decimal? ShippingWeightKilograms { get; set; }

    [StringLength(100, MinimumLength = 2)]
    public string? ShippingRecipientName { get; set; }

    [StringLength(300, MinimumLength = 5)]
    public string? ShippingAddress { get; set; }

    public decimal? ParcelLengthCentimeters { get; set; }

    public decimal? ParcelWidthCentimeters { get; set; }

    public decimal? ParcelHeightCentimeters { get; set; }

    private static readonly string[] ParcelDimensionMembers =
        [nameof(ParcelLengthCentimeters), nameof(ParcelWidthCentimeters), nameof(ParcelHeightCentimeters)];

    // Week 6 A1 (cognitive complexity, S3776): one long iterator split into rule groups. Every rule, message and
    // member name is unchanged and results come back in the same order (CreateCounterTransactionInputModelTests).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        ValidateQuantities()
            .Concat(ValidateMoneyOrder())
            .Concat(ValidateShippingService())
            .Concat(ValidateParcelDimensions());

    private IEnumerable<ValidationResult> ValidateQuantities()
    {
        if (Quantities.Any(pair => pair.Value < 0))
            yield return new ValidationResult("Product quantities cannot be negative.", [nameof(Quantities)]);
    }

    private IEnumerable<ValidationResult> ValidateMoneyOrder()
    {
        if (MoneyOrderAmount is { } amount && HasMoreThanTwoDecimals(amount))
            yield return new ValidationResult("Money order amounts must use no more than two decimal places.", [nameof(MoneyOrderAmount)]);

        if (MoneyOrderAmount is not null && !HasMoneyOrderParties())
            yield return new ValidationResult("Enter both the money order sender and recipient.",
                [nameof(MoneyOrderSenderName), nameof(MoneyOrderRecipientName)]);

        if (MoneyOrderAmount is null && HasAnyMoneyOrderDetail())
            yield return new ValidationResult("Enter a money order amount or clear the money order details.", [nameof(MoneyOrderAmount)]);

        if (MoneyOrderDocumentType is null && !string.IsNullOrWhiteSpace(MoneyOrderDocumentIdentifier))
            yield return new ValidationResult("Select an identity document type for its identifier.",
                [nameof(MoneyOrderDocumentType), nameof(MoneyOrderDocumentIdentifier)]);
    }

    private IEnumerable<ValidationResult> ValidateShippingService() =>
        ShippingRateId is null ? ValidateNoShippingService() : ValidateSelectedShippingService();

    private IEnumerable<ValidationResult> ValidateSelectedShippingService()
    {
        if (ShipmentType is null)
            yield return new ValidationResult("Select a shipment type.", [nameof(ShipmentType)]);

        if (ShippingWeightKilograms is not { } weight)
            yield return new ValidationResult("Enter a weight for the selected shipping service.", [nameof(ShippingWeightKilograms)]);
        else if (!IsPositiveWithTwoDecimals(weight))
            yield return InvalidWeight();

        if (string.IsNullOrWhiteSpace(ShippingRecipientName) || string.IsNullOrWhiteSpace(ShippingAddress))
            yield return new ValidationResult("Enter the recipient and destination address for the selected shipping service.",
                [nameof(ShippingRecipientName), nameof(ShippingAddress)]);

        if (ShipmentType == ApexPost.Domain.Enums.ShipmentType.Parcel && !HasAllParcelDimensions())
            yield return new ValidationResult("Enter all parcel dimensions for a parcel shipment.", ParcelDimensionMembers);

        if (ShipmentType == ApexPost.Domain.Enums.ShipmentType.Letter && HasAnyParcelDimension())
            yield return LetterWithDimensions();
    }

    private IEnumerable<ValidationResult> ValidateNoShippingService()
    {
        if (ShippingWeightKilograms is { } weight && !IsPositiveWithTwoDecimals(weight))
            yield return InvalidWeight();

        if (ShipmentType == ApexPost.Domain.Enums.ShipmentType.Letter && HasAnyParcelDimension())
            yield return LetterWithDimensions();

        if (ShipmentType is not null)
            yield return new ValidationResult("Select a shipping service or clear the shipment type.", [nameof(ShipmentType)]);

        if (HasAnyAddressDetail())
            yield return new ValidationResult("Select a shipping service or clear the shipment details.",
                [nameof(ShippingRateId), nameof(ShippingRecipientName), nameof(ShippingAddress)]);
    }

    private IEnumerable<ValidationResult> ValidateParcelDimensions() =>
        ParcelDimensions()
            .Where(dimension => dimension.Value is { } value && !IsPositiveWithTwoDecimals(value))
            .Select(dimension => new ValidationResult(
                "Parcel dimensions must be positive and use no more than two decimal places.", [dimension.FieldName]));

    private (decimal? Value, string FieldName)[] ParcelDimensions() =>
    [
        (ParcelLengthCentimeters, nameof(ParcelLengthCentimeters)),
        (ParcelWidthCentimeters, nameof(ParcelWidthCentimeters)),
        (ParcelHeightCentimeters, nameof(ParcelHeightCentimeters))
    ];

    private bool HasMoneyOrderParties() =>
        !string.IsNullOrWhiteSpace(MoneyOrderSenderName) && !string.IsNullOrWhiteSpace(MoneyOrderRecipientName);

    private bool HasAnyMoneyOrderDetail() =>
        !string.IsNullOrWhiteSpace(MoneyOrderSenderName) || !string.IsNullOrWhiteSpace(MoneyOrderRecipientName) ||
        MoneyOrderDocumentType is not null || !string.IsNullOrWhiteSpace(MoneyOrderDocumentIdentifier);

    private bool HasAnyParcelDimension() => Array.Exists(ParcelDimensions(), dimension => dimension.Value is not null);

    private bool HasAllParcelDimensions() => Array.TrueForAll(ParcelDimensions(), dimension => dimension.Value is not null);

    private bool HasAnyAddressDetail() =>
        !string.IsNullOrWhiteSpace(ShippingRecipientName) || !string.IsNullOrWhiteSpace(ShippingAddress) || HasAnyParcelDimension();

    private static bool HasMoreThanTwoDecimals(decimal value) => decimal.Round(value, 2) != value;

    private static bool IsPositiveWithTwoDecimals(decimal value) => value > 0 && !HasMoreThanTwoDecimals(value);

    private static ValidationResult InvalidWeight() =>
        new("Shipment weight must be positive and use no more than two decimal places.", [nameof(ShippingWeightKilograms)]);

    private static ValidationResult LetterWithDimensions() =>
        new("Letters do not have parcel dimensions.", ParcelDimensionMembers);
}
