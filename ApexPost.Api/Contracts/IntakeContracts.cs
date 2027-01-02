using System.ComponentModel.DataAnnotations;
using ApexPost.Application.Intakes;

namespace ApexPost.Api.Contracts;

/// <summary>Week 10: a counter intake sent by the Branch app (usually from its offline outbox).</summary>
public sealed class CreateIntakeRequest
{
    /// <summary>Tracking number of the received parcel, e.g. APX-10000001.</summary>
    [Required]
    [RegularExpression("^APX-[0-9]{8}$", ErrorMessage = "The tracking number must look like APX-12345678.")]
    public string? TrackingNumber { get; init; }

    /// <summary>Good, Damaged, Wet or Opened.</summary>
    [Required]
    public ParcelCondition? Condition { get; init; }

    /// <summary>Optional notes, at most 500 characters.</summary>
    [StringLength(CounterIntakeService.MaxNotesLength)]
    public string? Notes { get; init; }

    /// <summary>Latitude of the counter, when the phone had a location.</summary>
    [Range(-90, 90)]
    public double? Latitude { get; init; }

    /// <summary>Longitude of the counter, when the phone had a location.</summary>
    [Range(-180, 180)]
    public double? Longitude { get; init; }

    /// <summary>Reported accuracy of the location in metres.</summary>
    [Range(0, 100000)]
    public double? Accuracy { get; init; }

    /// <summary>When the parcel was received on the device (with its UTC offset).</summary>
    [Required]
    public DateTimeOffset? CapturedAt { get; init; }
}

/// <summary>A stored counter intake.</summary>
public sealed class IntakeResponse
{
    /// <summary>Server id of the intake.</summary>
    public required Guid Id { get; init; }

    /// <summary>Tracking number of the parcel.</summary>
    public required string TrackingNumber { get; init; }

    /// <summary>Good, Damaged, Wet or Opened.</summary>
    public required ParcelCondition Condition { get; init; }

    /// <summary>Notes, if any.</summary>
    public string? Notes { get; init; }

    /// <summary>Latitude, if the phone had a location.</summary>
    public double? Latitude { get; init; }

    /// <summary>Longitude, if the phone had a location.</summary>
    public double? Longitude { get; init; }

    /// <summary>Accuracy in metres.</summary>
    public double? Accuracy { get; init; }

    /// <summary>When the parcel was received on the device (UTC).</summary>
    public required DateTimeOffset CapturedAtUtc { get; init; }

    /// <summary>When the API stored the intake (UTC).</summary>
    public required DateTimeOffset ReceivedAtUtc { get; init; }

    /// <summary>The device that sent it (X-Device-Id).</summary>
    public string? DeviceId { get; init; }
}

public static class IntakeMappings
{
    public static IntakeResponse ToResponse(this CounterIntakeDetails intake) => new()
    {
        Id = intake.Id,
        TrackingNumber = intake.TrackingNumber,
        Condition = intake.Condition,
        Notes = intake.Notes,
        Latitude = intake.Latitude,
        Longitude = intake.Longitude,
        Accuracy = intake.AccuracyMetres,
        CapturedAtUtc = intake.CapturedAtUtc,
        ReceivedAtUtc = intake.ReceivedAtUtc,
        DeviceId = intake.DeviceId
    };
}
