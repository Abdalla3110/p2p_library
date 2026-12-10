using System;
using DAL.Models.Entities.Enums;

namespace DAL.Models.Entities;

public partial class KycDocument
{
    public int KycDocumentId { get; set; }
    public int UserId { get; set; }
    public string IdCardFrontPath { get; set; } = null!;
    public string IdCardBackPath { get; set; } = null!;
    public string SelfiePath { get; set; } = null!;
    public KycStatusEnum Status { get; set; }
    public string? RejectionReason { get; set; }
    public int? ReviewedByLibrarianId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public virtual User User { get; set; } = null!;
    public virtual User? ReviewedByLibrarian { get; set; }
}
