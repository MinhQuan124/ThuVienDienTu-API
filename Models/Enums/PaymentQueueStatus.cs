namespace ThuVienDienTuApi.Models.Enums;

public static class PaymentQueueStatus
{
    public const string Ready = "Ready";

    public const string Processing = "Processing";

    public const string Done = "Done";

    public const string Failed = "Failed";

    public const string Retry = "Retry";
}