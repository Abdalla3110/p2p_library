// CHANGED: governance decisions (tool approve/reject, dispute, KYC, claim, suspension) now write audit log rows.
using System.Security.Claims;
using BLL.Interfaces;
using DAL.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PL.Controllers;

[Authorize(Roles = "Librarian")]
public class LibraryController : Controller
{
    private readonly ILibrarianService _librarian;
    private readonly IUserService _users;
    private readonly IToolService _tools;
    private readonly IReservationService _reservations;
    private readonly IZoneService _zones;
    private readonly IReviewService _reviews;
    private readonly IAuditService _audit;

    public LibraryController(ILibrarianService librarian, IUserService users, IToolService tools,
        IReservationService reservations, IZoneService zones, IReviewService reviews, IAuditService audit)
    {
        _librarian = librarian;
        _users = users;
        _tools = tools;
        _reservations = reservations;
        _zones = zones;
        _reviews = reviews;
        _audit = audit;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("Admin");

    /* ---------------- Dashboard ---------------- */

    public async Task<IActionResult> Index()
    {
        var d = await _librarian.GetDashboardAsync(CurrentUserId);
        ViewBag.OpenDisputes = d.OpenDisputes;
        ViewBag.PendingAudits = d.PendingAudits;
        ViewBag.PendingTools = d.PendingTools;
        ViewBag.PendingKyc = d.PendingKyc;
        ViewBag.OpenLateReturns = d.OpenLateReturns;
        ViewBag.MyTasks = d.MyTasks;
        ViewBag.RecentDisputes = d.RecentDisputes;
        return View();
    }

    /* ---------------- Tasks ---------------- */

    public async Task<IActionResult> Tasks()
    {
        var tasks = await _librarian.GetMyTasksAsync(CurrentUserId);
        return View(tasks);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteTask(int id)
    {
        await _librarian.CompleteTaskAsync(id, CurrentUserId);
        return RedirectToAction(nameof(Tasks));
    }

    /* ---------------- Disputes ---------------- */

    public async Task<IActionResult> Disputes(string? status)
    {
        ViewBag.Status = status;
        ViewBag.Disputes = await _librarian.GetDisputesAsync(status);
        ViewBag.Statuses = new[] { "Open", "InReview", "Resolved", "Rejected", "Reopened" };
        return View();
    }

    public async Task<IActionResult> DisputeDetails(int id)
    {
        var d = await _librarian.GetDisputeForReviewAsync(id, CurrentUserId);
        if (d is null) return NotFound();
        return View(d);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveDispute(int id, string resolution, string? notes, decimal? refundAmount)
    {
        if (!Enum.TryParse<DisputeResolutionEnum>(resolution, out var parsed))
        {
            TempData["Error"] = "Invalid resolution.";
            return RedirectToAction(nameof(Disputes));
        }
        await _librarian.ResolveDisputeAsync(id, parsed, notes, refundAmount);
        await _audit.LogAsync(CurrentUserId, "Resolve", "Dispute", id,
            $"resolution={parsed}; refund={refundAmount?.ToString() ?? "none"}");
        TempData["Success"] = "Dispute resolved.";
        return RedirectToAction(nameof(DisputeDetails), new { id });
    }

    /* ---------------- Insurance Claims ---------------- */

    public async Task<IActionResult> Claims(string? status)
    {
        ViewBag.Status = status;
        ViewBag.Claims = await _librarian.GetClaimsAsync(status);
        ViewBag.Statuses = new[] { "Open", "InReview", "Approved", "Rejected" };
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewClaim(int id, bool approve, string? notes, decimal? payout)
    {
        await _librarian.ReviewClaimAsync(id, approve, notes, payout);
        await _audit.LogAsync(CurrentUserId, approve ? "Approve" : "Reject",
            "Claim", id, $"payout={payout?.ToString() ?? "none"}");
        TempData["Success"] = "Claim reviewed.";
        return RedirectToAction(nameof(Claims));
    }

    /* ---------------- Late Returns ---------------- */

    public async Task<IActionResult> LateReturns(string? status)
    {
        ViewBag.Status = status;
        ViewBag.LateReturns = await _librarian.GetLateReturnsAsync(status);
        ViewBag.Statuses = new[] { "Warning", "FineApplied", "Frozen", "AccountFrozen", "Resolved" };
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveLateReturn(int id)
    {
        await _librarian.ResolveLateReturnAsync(id);
        return RedirectToAction(nameof(LateReturns));
    }

    /* ---------------- Blacklist ---------------- */

    public async Task<IActionResult> Blacklist()
    {
        ViewBag.Suspensions = await _users.GetSuspensionsAsync();
        ViewBag.Users = await _users.GetActiveUsersAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SuspendUser(int userId, SuspensionReasonEnum reason, string? description, int? days)
    {
        var err = await _users.SuspendUserAsync(userId, reason, description, days, CurrentUserId);
        if (err == "SELF") TempData["Error"] = "You cannot suspend yourself.";
        else
        {
            await _audit.LogAsync(CurrentUserId, "Suspension", "User", userId,
                $"reason={reason}; days={days?.ToString() ?? "indefinite"}");
            TempData["Success"] = "User suspended.";
        }
        return RedirectToAction(nameof(Blacklist));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LiftSuspension(int id)
    {
        await _users.LiftSuspensionAsync(id, CurrentUserId);
        return RedirectToAction(nameof(Blacklist));
    }

    /* ---------------- Tools approval ---------------- */

    public async Task<IActionResult> Tools(string? status)
    {
        ViewBag.Status = status;
        ViewBag.Tools = await _tools.GetToolsForApprovalAsync(status);
        ViewBag.Statuses = new[] { "PendingApproval", "Available", "Rented", "Maintenance", "Locked", "Unfit" };
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveTool(int id)
    {
        await _tools.ApproveToolAsync(id);
        await _audit.LogAsync(CurrentUserId, "Approve", "Tool", id,
            "librarian approved tool listing");
        return RedirectToAction(nameof(Tools));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectTool(int id)
    {
        await _tools.RejectToolAsync(id);
        await _audit.LogAsync(CurrentUserId, "Reject", "Tool", id,
            "librarian rejected tool listing");
        return RedirectToAction(nameof(Tools));
    }

    /* ---------------- Users / KYC ---------------- */

    public async Task<IActionResult> Users(string? kyc)
    {
        ViewBag.Kyc = kyc;
        ViewBag.Users = await _users.GetUsersForKycAsync(kyc);
        ViewBag.KycStatuses = new[] { "NotVerified", "Pending", "Approved", "Rejected" };
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewKyc(int id, bool approve)
    {
        await _users.ReviewKycAsync(id, approve, CurrentUserId);
        await _audit.LogAsync(CurrentUserId, approve ? "KycApprove" : "KycReject",
            "User", id, approve ? "KYC approved" : "KYC rejected");
        return RedirectToAction(nameof(Users));
    }

    public async Task<IActionResult> KycReview(int userId)
    {
        var user = await _users.GetProfileAsync(userId);
        if (user is null) return NotFound();
        var uid = CurrentUserId;
        var isAdmin = IsAdmin;
        ViewBag.User = user;
        ViewBag.HasId = (await _users.GetKycImageAsync(userId, "id", uid, isAdmin)).Ok;
        ViewBag.HasBack = (await _users.GetKycImageAsync(userId, "back", uid, isAdmin)).Ok;
        ViewBag.HasSelfie = (await _users.GetKycImageAsync(userId, "selfie", uid, isAdmin)).Ok;
        return View();
    }

    /// <summary>Serves a private KYC image — only the assigned zone librarian or admin.</summary>
    [HttpGet]
    public async Task<IActionResult> KycImage(int userId, string type)
    {
        var (ok, err, path, contentType) = await _users.GetKycImageAsync(userId, type, CurrentUserId, IsAdmin);
        if (!ok || path is null) return NotFound();
        return PhysicalFile(path, contentType!);
    }

    /* ---------------- Bookings (all) ---------------- */

    public async Task<IActionResult> Bookings(string? status)
    {
        ViewBag.Status = status;
        ViewBag.Bookings = await _reservations.GetAllBookingsAsync(status);
        ViewBag.Statuses = new[] { "Pending", "Approved", "Paid", "Active", "Returned", "Completed", "Rejected", "Cancelled", "Expired", "Disputed" };
        return View();
    }

    /* ---------------- Broadcasts ---------------- */

    public async Task<IActionResult> Broadcasts()
    {
        ViewBag.Broadcasts = await _librarian.GetBroadcastsAsync();
        ViewBag.Zones = await _zones.GetAllAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendBroadcast(int? zoneId, string title, string message, string priority)
    {
        var recipients = await _librarian.SendBroadcastAsync(zoneId, title, message, priority, CurrentUserId);
        TempData["Success"] = $"Broadcast sent to {recipients} users.";
        return RedirectToAction(nameof(Broadcasts));
    }

    /* ---------------- Zones ---------------- */

    public async Task<IActionResult> Zones()
    {
        var overview = await _zones.GetOverviewAsync();
        ViewBag.Zones = overview.Select(r => r.Zone).ToList();
        ViewBag.MemberCounts = overview.ToDictionary(r => r.Zone.ZoneId, r => r.MemberCount);
        ViewBag.ToolCounts = overview.ToDictionary(r => r.Zone.ZoneId, r => r.ToolCount);
        return View();
    }

    /* ---------------- Review complaints ---------------- */

    public async Task<IActionResult> Complaints(string? status)
    {
        ViewBag.Status = status;
        ViewBag.Complaints = await _reviews.GetComplaintsAsync(status);
        ViewBag.Statuses = new[] { "Pending", "Approved", "Rejected" };
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DecideComplaint(int id, bool hideReview, string? decision)
    {
        var ok = await _reviews.DecideComplaintAsync(id, hideReview, decision, CurrentUserId);
        TempData[ok ? "Success" : "Error"] = ok
            ? (hideReview ? "Complaint upheld — review hidden." : "Complaint dismissed.")
            : "Could not decide this complaint.";
        return RedirectToAction(nameof(Complaints));
    }
}
