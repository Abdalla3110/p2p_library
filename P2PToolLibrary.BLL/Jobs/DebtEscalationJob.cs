using DAL.Data;
using DAL.Models.Entities;
using DAL.Models.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BLL.Jobs;

/// <summary>
/// Hourly: debts past their deadline become Escalated (legal-action notice sent once).
/// </summary>
public class DebtEscalationJob : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceProvider _services;
    private readonly ILogger<DebtEscalationJob> _logger;

    public DebtEscalationJob(IServiceProvider services, ILogger<DebtEscalationJob> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.UtcNow;

                var due = await db.Debts
                    .Include(d => d.User)
                    .Where(d => d.Status == DebtStatusEnum.Active && d.DeadlineAt < now)
                    .ToListAsync(stoppingToken);

                foreach (var debt in due)
                {
                    debt.Status = DebtStatusEnum.Escalated;
                    db.Notifications.Add(new Notification
                    {
                        UserId = debt.UserId, Type = "Debt", Title = "Debt escalated",
                        Message = $"Your outstanding debt of {debt.Amount:0.00} EGP ({debt.Reason}) has been escalated — legal action notice. Pay immediately to avoid further action.",
                        Priority = NotificationPriorityEnum.High, CreatedAt = now,
                    });
                }
                if (due.Count > 0) await db.SaveChangesAsync(stoppingToken);
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DebtEscalationJob failed");
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
        }
    }
}
