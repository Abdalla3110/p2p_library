using BLL.Interfaces;
using DAL.Data;
using DAL.Models.Entities;
using Microsoft.EntityFrameworkCore;
using DAL.Models.Entities.Enums;

namespace BLL.Services;

/// <summary>Creates damage reports and auto-opens a linked dispute for librarian review.</summary>
public class DamageReportService : IDamageReportService
{
    private readonly AppDbContext _db;
    private readonly IDisputeService _disputes;

    public DamageReportService(AppDbContext db, IDisputeService disputes)
    {
        _db = db;
        _disputes = disputes;
    }

    public async Task<DamageReportResult> ReportAsync(int bookingId, int userId, bool isStaff,
        string? description, string? photoUrl)
    {
        var booking = await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new DamageReportResult { Error = "NOT_FOUND" };
        if (!isStaff && userId != booking.BorrowerUserId && userId != booking.LenderUserId)
            return new DamageReportResult { Error = "FORBIDDEN" };

        var report = new DamageReport
        {
            BookingId = booking.BookingId,
            ToolId = booking.ToolId,
            ReportedByUserId = userId,
            Description = description,
            PhotoUrl = photoUrl,
            Status = DamageReportStatusEnum.Open,
            CreatedAt = DateTime.UtcNow,
        };
        _db.DamageReports.Add(report);
        await _db.SaveChangesAsync();

        var otherId = userId == booking.BorrowerUserId ? booking.LenderUserId : booking.BorrowerUserId;
        var dispute = await _disputes.OpenDisputeAsync(
            booking.BookingId, userId, DisputeTypeEnum.Damage,
            description ?? "Damage reported during rental.",
            againstUserId: otherId,
            damagePhotoUrl: photoUrl);
        report.DisputeId = dispute.DisputeId;
        report.Status = DamageReportStatusEnum.InReview;
        await _db.SaveChangesAsync();

        return new DamageReportResult { Success = true, ReportId = report.DamageReportId };
    }

    public async Task<(bool Ok, string? Error)> AddCommentAsync(int reportId, int userId, string body)
    {
        var report = await _db.DamageReports.Include(d => d.Booking).FirstOrDefaultAsync(d => d.DamageReportId == reportId);
        if (report is null) return (false, "NOT_FOUND");
        var b = report.Booking;
        if (userId != report.ReportedByUserId && userId != b.BorrowerUserId && userId != b.LenderUserId)
            return (false, "FORBIDDEN");
        if (string.IsNullOrWhiteSpace(body)) return (false, "EMPTY");
        _db.DamageReportComments.Add(new DamageReportComment
        {
            DamageReportId = reportId, UserId = userId, Body = body.Trim(), CreatedAt = DateTime.UtcNow,
        });
        if (report.Status == DamageReportStatusEnum.Open) report.Status = DamageReportStatusEnum.InReview;
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<List<DamageReportComment>> GetCommentsAsync(int reportId) =>
        await _db.DamageReportComments.Include(c => c.User)
            .Where(c => c.DamageReportId == reportId).OrderBy(c => c.CreatedAt).ToListAsync();

    public async Task<DamageReport?> GetReportAsync(int reportId) =>
        await _db.DamageReports.Include(d => d.Booking).Include(d => d.Comments).ThenInclude(c => c.User)
            .FirstOrDefaultAsync(d => d.DamageReportId == reportId);
}
