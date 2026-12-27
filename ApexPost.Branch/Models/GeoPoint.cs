namespace ApexPost.Branch.Models;

/// <summary>A latitude / longitude pair in degrees (shown through CoordinatesToTextConverter).</summary>
public sealed record GeoPoint(double Latitude, double Longitude);
