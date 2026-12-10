using BLL.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BLL.Jobs;

/// <summary>
/// Hourly: expires pending requests past their start date and approved bookings
/// whose 12-hour payment deadline passed.
/// </summary>
public class BookingLifecycleJob : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceProvider _services;
    private readonly ILogger<BookingLifecycleJob> _logger;

    public BookingLifecycleJob(IServiceProvider services, ILogger<BookingLifecycleJob> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(3), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _services.CreateScope();
                var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
                var expiredPending = await reservations.ExpireOverduePendingAsync();
                var expiredUnpaid = await reservations.ExpireUnpaidApprovedAsync();
                if (expiredPending + expiredUnpaid > 0)
                    _logger.LogInformation("BookingLifecycleJob: expired {P} pending, {U} unpaid", expiredPending, expiredUnpaid);
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BookingLifecycleJob failed");
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
        }
    }
}
