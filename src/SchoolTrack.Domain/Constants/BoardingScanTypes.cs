namespace SchoolTrack.Domain.Constants;

/// <summary>
/// Canonical scan event types for student bus ingress and egress.
/// </summary>
public static class BoardingScanTypes
{
    public const string Boarding = "Boarding";
    public const string DropOff = "DropOff";
    public const string BoardingCancelled = "BoardingCancelled";

    public const string EventBoarding = "BOARDING";
    public const string EventDropping = "DROPPING";

    public const string StatusConfirmed = "CONFIRMED";
    public const string StatusRejected = "REJECTED";
    public const string StatusDuplicate = "DUPLICATE";

    public const string MethodBarcode = "BARCODE";
    public const string MethodRfid = "RFID";
    public const string MethodManual = "MANUAL";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Boarding,
        DropOff,
        BoardingCancelled
    };
}

