using System;
using DAL.Models.Entities.Enums;

namespace DAL.Models.Entities;

public partial class Debt
{
    public int DebtId { get; set; }
    public int UserId { get; set; }
    public decimal Amount { get; set; }
    public DebtReasonEnum Reason { get; set; }
    public int? BookingId { get; set; }
    public DebtStatusEnum Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime DeadlineAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public virtual User User { get; set; } = null!;
    public virtual Booking? Booking { get; set; }
}
