using System;
using DAL.Models.Entities.Enums;

namespace DAL.Models.Entities;

public partial class ReviewComplaint
{
    public int ReviewComplaintId { get; set; }
    public int RatingId { get; set; }
    public int ReporterUserId { get; set; }
    public string Reason { get; set; } = null!;
    public string? Description { get; set; }
    public ReviewComplaintStatusEnum Status { get; set; }
    public string? LibrarianDecision { get; set; }
    public int? DecidedByLibrarianId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public virtual Rating Rating { get; set; } = null!;
    public virtual User ReporterUser { get; set; } = null!;
    public virtual User? DecidedByLibrarian { get; set; }
}
