namespace ApexPost.Branch.Models;

/// <summary>Why the scanner was opened: scanner?purpose=find | intake | bag.</summary>
public static class ScanPurpose
{
    public const string Find = "find";
    public const string Intake = "intake";
    public const string Bag = "bag";
}

/// <summary>A value read by the camera (with its barcode format) or typed by hand.</summary>
public sealed record ScanInput(string Value, string Format, bool FromCamera);
