// CHANGED: Email options + SMTP sender + OTP service DI; RequireConfirmedEmail enabled.
using System;
using BLL.Options;
using DAL.Data;
using DAL.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Views live in "/Views".
builder.Services.Configure<RazorViewEngineOptions>(options =>
{
    options.ViewLocationFormats.Clear();
    options.ViewLocationFormats.Add("/Views/{1}/{0}.cshtml");
    options.ViewLocationFormats.Add("/Views/Shared/{0}.cshtml");
});

builder.Services.AddSignalR();

// rate limiting: strict on auth endpoints, relaxed global
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("auth", httpContext =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped(typeof(DAL.Repositories.IRepository<>), typeof(DAL.Repositories.Repository<>));
builder.Services.AddScoped<DAL.Repositories.IUnitOfWork, DAL.Repositories.UnitOfWork>();

builder.Services.AddScoped<BLL.Interfaces.IAuthService, BLL.Services.AuthService>();
builder.Services.AddScoped<BLL.Interfaces.IDisputeService, BLL.Services.DisputeService>();
builder.Services.AddScoped<BLL.Interfaces.IReservationService, BLL.Services.ReservationService>();
builder.Services.AddScoped<BLL.Interfaces.IToolService, BLL.Services.ToolService>();
builder.Services.AddScoped<BLL.Interfaces.IMessageService, BLL.Services.MessageService>();
builder.Services.AddScoped<BLL.Interfaces.INotificationService, BLL.Services.NotificationService>();
builder.Services.AddScoped<BLL.Interfaces.IUserService, BLL.Services.UserService>();
builder.Services.AddScoped<BLL.Interfaces.IDepositService, BLL.Services.DepositService>();
builder.Services.AddScoped<BLL.Interfaces.IPromoCodeService, BLL.Services.PromoCodeService>();
builder.Services.AddScoped<BLL.Interfaces.ILibrarianService, BLL.Services.LibrarianService>();
builder.Services.AddScoped<BLL.Interfaces.IReportService, BLL.Services.ReportService>();
builder.Services.AddScoped<BLL.Interfaces.IReviewService, BLL.Services.ReviewService>();
builder.Services.AddScoped<BLL.Interfaces.IPenaltyService, BLL.Services.PenaltyService>();
builder.Services.AddScoped<BLL.Interfaces.IAuditService, BLL.Services.AuditService>();
builder.Services.AddScoped<BLL.Interfaces.ICategoryService, BLL.Services.CategoryService>();
builder.Services.AddScoped<BLL.Interfaces.IToolDocumentService, BLL.Services.ToolDocumentService>();
builder.Services.AddScoped<BLL.Interfaces.IZoneService, BLL.Services.ZoneService>();
builder.Services.AddScoped<BLL.Interfaces.IDamageReportService, BLL.Services.DamageReportService>();
builder.Services.AddScoped<BLL.Interfaces.IClaimService, BLL.Services.ClaimService>();
builder.Services.AddScoped<BLL.Interfaces.IAdminService, BLL.Services.AdminService>();
builder.Services.AddScoped<BLL.Interfaces.IEmailOtpService, BLL.Services.EmailOtpService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddScoped<BLL.Interfaces.IEmailSender, BLL.Services.SmtpEmailSender>();

builder.Services.AddHostedService<BLL.Jobs.BookingLifecycleJob>();
builder.Services.AddHostedService<BLL.Jobs.DebtEscalationJob>();
builder.Services.AddHostedService<BLL.Jobs.LateReturnJob>();

builder.Services.AddIdentityCore<User>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 6;
    o.Password.RequireNonAlphanumeric = true;
    o.Password.RequireDigit = true;
    o.Password.RequireUppercase = true;
    o.Password.RequireLowercase = true;
    o.SignIn.RequireConfirmedEmail = true;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddRoles<Role>()
.AddEntityFrameworkStores<AppDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.LoginPath = "/Home/Login";
        options.AccessDeniedPath = "/Home/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = SecurityStampValidator.ValidatePrincipalAsync;
    })
    .AddCookie(IdentityConstants.ExternalScheme)
    .AddCookie(IdentityConstants.TwoFactorUserIdScheme)
    .AddCookie(IdentityConstants.TwoFactorRememberMeScheme);

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    // Demo setting. The default is 30 minutes; production keeps the
    // default because every validation hits the database.
    options.ValidationInterval = TimeSpan.FromSeconds(30);
});

builder.Services.AddAuthorization();

var app = builder.Build();

// Keep schema setup and demo accounts limited to the Development environment.
if (app.Environment.IsDevelopment())
    await PL.Data.DatabaseInitializer.InitializeAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseRateLimiter();

// security headers on every response
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseAuthentication();
app.UseAuthorization();

// health check endpoint
app.MapGet("/health", async (AppDbContext db) =>
{
    try
    {
        var ok = await db.Database.CanConnectAsync();
        return ok ? Results.Ok(new { status = "healthy", db = "up" })
                  : Results.Json(new { status = "degraded", db = "down" }, statusCode: 503);
    }
    catch { return Results.Json(new { status = "unhealthy", db = "down" }, statusCode: 503); }
});

app.MapHub<BLL.Hubs.ChatHub>("/hubs/chat");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
