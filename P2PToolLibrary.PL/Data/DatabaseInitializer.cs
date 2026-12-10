using System;
using DAL.Data;
using DAL.Models.Entities;
using DAL.Models.Entities.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace PL.Data;

/// <summary>Creates/updates the database and inserts small development-only sample data.</summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<Role>>();

        await db.Database.MigrateAsync();

        var roleNames = new[] { "Member", "Librarian", "Admin" };
        foreach (var name in roleNames)
        {
            if (await roleManager.FindByNameAsync(name) is null)
            {
                var roleResult = await roleManager.CreateAsync(new Role { Name = name });
                if (!roleResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Failed to create role {name}: " +
                        string.Join(" ", roleResult.Errors.Select(e => e.Description)));
            }
        }

        var zoneNames = new[] { "Nasr City", "Maadi", "Heliopolis", "Dokki", "Zamalek" };
        foreach (var name in zoneNames)
        {
            if (!await db.Zones.AnyAsync(z => z.Name == name))
                db.Zones.Add(new Zone { Name = name, CreatedAt = DateTime.UtcNow });
        }

        var categories = new (string Name, string Icon)[]
        {
            ("Power Tools", "fas fa-bolt"),
            ("Hand Tools", "fas fa-screwdriver-wrench"),
            ("Garden", "fas fa-seedling"),
            ("3D Printing", "fas fa-cube")
        };
        foreach (var (name, icon) in categories)
        {
            if (!await db.ToolCategories.AnyAsync(c => c.Name == name))
                db.ToolCategories.Add(new ToolCategory { Name = name, Icon = icon, CreatedAt = DateTime.UtcNow });
        }
        await db.SaveChangesAsync();

        if (!await db.PlatformSettings.AnyAsync())
        {
            db.PlatformSettings.Add(new PlatformSetting
            {
                PlatformCommissionPercentage = 18,
                InsurancePercentage = 5,
                DefaultDepositPercentage = 20,
                DefaultMaxBorrowDays = 7,
                DefaultCleaningBufferHours = 10,
                LateReturnGraceHours = 24,
                LateReturnPenaltyPerDay = 50,
                PaymentDeadlineHours = 12,
                DebtDeadlineDays = 14,
                CancellationFeePercent = 20,
                CancellationGraceHours = 2,
                LateFineDay1Amount = 50,
                LateFineDay2Amount = 100,
                LateFineWeekAmount = 300,
                BookingAutoApproveEnabled = false,
                EmailBookingConfirmationsEnabled = true,
                SmsLateReturnAlertsEnabled = true,
                PushNotificationsEnabled = true,
                WeeklyMaintenanceRemindersEnabled = true,
                PlatformPaused = false,
                UpdatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var nasrCityId = await db.Zones.Where(z => z.Name == "Nasr City").Select(z => z.ZoneId).SingleAsync();
        var roleIds = await db.Roles.ToDictionaryAsync(r => r.Name!, r => r.Id);

        var demoUsers = new[]
        {
            new DemoUser("test@example.com", "Test Member", "NewPass@123", "Member", "MEMBER1001"),
            new DemoUser("librarian@toolshare.local", "Demo Librarian", "Lib@12345", "Librarian", "LIBRARIAN1"),
            new DemoUser("admin@toolshare.local", "Demo Admin", "Lib@12345", "Admin", "ADMIN10001")
        };

        foreach (var demo in demoUsers)
        {
            var user = await userManager.FindByEmailAsync(demo.Email);
            if (user is null)
            {
                user = new User
                {
                    UserName = demo.Email,
                    LockoutEnabled = true,
                    RoleId = roleIds[demo.Role],
                    FullName = demo.Name,
                    Email = demo.Email,
                    EmailConfirmed = true,
                    KycStatus = KycStatusEnum.Approved,
                    Tier = demo.Role == "Admin" || demo.Role == "Librarian" ? MembershipTierEnum.Staff : MembershipTierEnum.Member,
                    TrustScore = 80,
                    RatingAverage = 0,
                    ReviewCount = 0,
                    IsVerified = true,
                    IsActive = true,
                    ZoneId = nasrCityId,
                    ReferralCode = demo.ReferralCode,
                    EmailNotificationsEnabled = true,
                    SmsNotificationsEnabled = false,
                    PushNotificationsEnabled = true,
                    WalletBalance = 1000,
                    DebtBalance = 0,
                    IsFrozen = false,
                    JoinedAt = DateTime.UtcNow
                };
                var createResult = await userManager.CreateAsync(user, demo.Password);
                if (!createResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Failed to create demo user {demo.Email}: " +
                        string.Join(" ", createResult.Errors.Select(e => e.Description)));
                var roleResult = await userManager.AddToRoleAsync(user, demo.Role);
                if (!roleResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Failed to assign role {demo.Role} to {demo.Email}: " +
                        string.Join(" ", roleResult.Errors.Select(e => e.Description)));
            }
        }

        // repair loop: sync Identity membership to the user's own RoleId (or the demo role
        // as fallback). An admin's deliberate role change survives restarts; IsActive is
        // never touched by the seeder.
        foreach (var demo in demoUsers)
        {
            var u = await userManager.FindByEmailAsync(demo.Email);
            if (u is null) continue;

            string expected;
            var roleById = await roleManager.FindByIdAsync(u.RoleId.ToString());
            if (roleById?.Name is { } roleName)
            {
                expected = roleName;
            }
            else
            {
                if (await roleManager.FindByNameAsync(demo.Role) is null)
                    throw new InvalidOperationException(
                        $"Cannot repair {demo.Email}: RoleId {u.RoleId} has no matching role " +
                        $"and fallback role '{demo.Role}' does not exist.");
                expected = demo.Role;
            }

            var currentRoles = await userManager.GetRolesAsync(u);
            var changed = false;

            if (!currentRoles.Contains(expected))
            {
                var addResult = await userManager.AddToRoleAsync(u, expected);
                if (!addResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Failed to assign role {expected} to {demo.Email}: " +
                        string.Join(" ", addResult.Errors.Select(e => e.Description)));
                changed = true;
            }

            foreach (var stale in currentRoles.Where(r => r != expected).ToList())
            {
                var removeResult = await userManager.RemoveFromRoleAsync(u, stale);
                if (!removeResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Failed to remove role {stale} from {demo.Email}: " +
                        string.Join(" ", removeResult.Errors.Select(e => e.Description)));
                changed = true;
            }

            // bump the stamp only when membership actually changed — this runs on every startup
            if (changed)
            {
                var stampResult = await userManager.UpdateSecurityStampAsync(u);
                if (!stampResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Failed to update security stamp for {demo.Email}: " +
                        string.Join(" ", stampResult.Errors.Select(e => e.Description)));
            }
        }

        if (!await db.Tools.AnyAsync())
        {
            var memberId = await db.Users.Where(u => u.Email == "test@example.com").Select(u => u.Id).SingleAsync();
            var powerToolsId = await db.ToolCategories.Where(c => c.Name == "Power Tools").Select(c => c.CategoryId).SingleAsync();
            var handToolsId = await db.ToolCategories.Where(c => c.Name == "Hand Tools").Select(c => c.CategoryId).SingleAsync();
            var gardenId = await db.ToolCategories.Where(c => c.Name == "Garden").Select(c => c.CategoryId).SingleAsync();
            var now = DateTime.UtcNow;

            db.Tools.AddRange(
                new Tool { OwnerUserId = memberId, CategoryId = powerToolsId, ZoneId = nasrCityId, Name = "Bosch Cordless Drill", Brand = "Bosch", Description = "18V cordless drill, suitable for home projects.", Condition = ToolConditionEnum.Excellent, Status = ToolStatusEnum.Available, PricePerHour = 25, PricePerDay = 150, PricePerWeek = 800, DepositAmount = 300, EstimatedValue = 1500, InsurancePercentage = 5, MaxBorrowDays = 7, CleaningBufferHours = 10, UsageHours = 0, TotalRentals = 0, RatingAverage = 0, ReviewCount = 0, IsHighValue = false, IsActive = true, CreatedAt = now, UpdatedAt = now },
                new Tool { OwnerUserId = memberId, CategoryId = powerToolsId, ZoneId = nasrCityId, Name = "Makita Angle Grinder", Brand = "Makita", Description = "4.5 inch angle grinder in good working condition.", Condition = ToolConditionEnum.Good, Status = ToolStatusEnum.Available, PricePerHour = 30, PricePerDay = 180, PricePerWeek = 950, DepositAmount = 350, EstimatedValue = 1750, InsurancePercentage = 5, MaxBorrowDays = 5, CleaningBufferHours = 10, UsageHours = 0, TotalRentals = 0, RatingAverage = 0, ReviewCount = 0, IsHighValue = false, IsActive = true, CreatedAt = now, UpdatedAt = now },
                new Tool { OwnerUserId = memberId, CategoryId = handToolsId, ZoneId = nasrCityId, Name = "Stanley Home Tool Kit", Brand = "Stanley", Description = "Basic toolkit for common repairs around the house.", Condition = ToolConditionEnum.Good, Status = ToolStatusEnum.Available, PricePerHour = 15, PricePerDay = 80, PricePerWeek = 400, DepositAmount = 150, EstimatedValue = 750, InsurancePercentage = 5, MaxBorrowDays = 7, CleaningBufferHours = 10, UsageHours = 0, TotalRentals = 0, RatingAverage = 0, ReviewCount = 0, IsHighValue = false, IsActive = true, CreatedAt = now, UpdatedAt = now },
                new Tool { OwnerUserId = memberId, CategoryId = gardenId, ZoneId = nasrCityId, Name = "Fiskars Garden Shears", Brand = "Fiskars", Description = "Garden pruning shears for everyday gardening.", Condition = ToolConditionEnum.Excellent, Status = ToolStatusEnum.Available, PricePerHour = 10, PricePerDay = 50, PricePerWeek = 250, DepositAmount = 100, EstimatedValue = 500, InsurancePercentage = 5, MaxBorrowDays = 7, CleaningBufferHours = 10, UsageHours = 0, TotalRentals = 0, RatingAverage = 0, ReviewCount = 0, IsHighValue = false, IsActive = true, CreatedAt = now, UpdatedAt = now }
            );
            await db.SaveChangesAsync();
        }
    }

    private sealed record DemoUser(string Email, string Name, string Password, string Role, string ReferralCode);
}
