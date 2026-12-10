using System;

namespace DAL.Models.Entities;

public partial class DamageReportComment
{
    public int DamageReportCommentId { get; set; }
    public int DamageReportId { get; set; }
    public int UserId { get; set; }
    public string Body { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    public virtual DamageReport DamageReport { get; set; } = null!;
    public virtual User User { get; set; } = null!;
}
