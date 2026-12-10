using DAL.Models.Entities;
using BLL.ViewModels;

namespace BLL.Interfaces;

public class DamageReportResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public int? ReportId { get; set; }
}

public interface IDamageReportService
{
    Task<DamageReportResult> ReportAsync(int bookingId, int userId, bool isStaff, string? description, string? photoUrl);
    Task<(bool Ok, string? Error)> AddCommentAsync(int reportId, int userId, string body);
    Task<List<DamageReportComment>> GetCommentsAsync(int reportId);
    Task<DamageReport?> GetReportAsync(int reportId);
}
