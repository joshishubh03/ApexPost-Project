namespace ApexPost.Branch.Offline;

/// <summary>
/// D3: the database file is not encrypted (Community Edition), so the recipient's phone number is kept masked in the
/// shipments cache ("•••••••4567"); the full number is only shown when the shipment is loaded from the API.
/// </summary>
public static class PhoneMask
{
    public static string Mask(string phone) =>
        phone.Length <= 4 || IsMasked(phone) ? phone : new string('•', phone.Length - 4) + phone[^4..];

    public static bool IsMasked(string phone) => phone.Contains('•');
}
