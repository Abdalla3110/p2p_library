namespace DAL.Models.Entities.Enums;

public enum HandoverStatusEnum
{
    Scheduled,
    PendingQR,
    Verified,
    FailedScan,
    ManualOverride,
    Expired
}
