# P2P Tool Library

A peer-to-peer tool-rental platform built with **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core 10**, and **SQL Server**.

## Solution structure

- `P2PToolLibrary.PL/` — MVC web app, controllers, Razor views, static assets, startup configuration.
- `P2PToolLibrary.BLL/` — business logic, services, view models, SignalR hub, background jobs.
- `P2PToolLibrary.DAL/` — EF Core entities, configurations, repositories, and migrations.
- `database/schema.sql` — reference SQL schema; migrations are the startup database source of truth.

## Requirements

- .NET 10 SDK
- SQL Server running and reachable using the connection string in `P2PToolLibrary.PL/appsettings.json`
- Visual Studio 2022 with the ASP.NET and web development workload (or VS Code)

## Run from Visual Studio

1. Open `P2PToolLibrary.slnx`.
2. Set `P2PToolLibrary.PL` as the startup project.
3. Check `ConnectionStrings:DefaultConnection` in `P2PToolLibrary.PL/appsettings.json`.
4. Select the **http** launch profile and press **F5** / **Start**.

The Development environment automatically applies pending EF Core migrations and inserts missing demo roles, categories, zones, accounts, and sample tools. This setup is idempotent: it does not recreate existing demo records or delete user data. The app will stop with a database error if SQL Server is unavailable or the migrations cannot be applied.

> Important: the latest migration removes several legacy tables from the earlier project design. Back up an existing database before the first run. For a fresh local setup, create an empty database and let the application apply migrations.

## Run from the repository folder

```powershell
 dotnet restore P2PToolLibrary.slnx
 dotnet build P2PToolLibrary.slnx
 dotnet run --project P2PToolLibrary.PL/P2PToolLibrary.PL.csproj --launch-profile http
```

Or double-click `start.bat` on Windows.

## Development demo accounts

| Role | Email | Password |
|---|---|---|
| Member | `test@example.com` | `NewPass@123` |
| Librarian | `librarian@toolshare.local` | `Lib@12345` |
| Admin | `admin@toolshare.local` | `Lib@12345` |

Demo accounts are created only in the Development environment. Passwords use the same PBKDF2-SHA256 format verified by the application's login service. Change or remove these credentials before any production deployment.

## Email configuration (SMTP)

Account confirmation and password reset send a 6-digit code by email via `System.Net.Mail`. Email is **disabled by default** (`Email:Enabled=false`); with it off, registration still works but shows "we could not send the code" and no email is sent. In Development the code is always written to the console log as a `DEV OTP` warning so the demo works without SMTP.

To enable real SMTP for local development, use user-secrets (never commit the password):

```bash
dotnet user-secrets init --project P2PToolLibrary.PL
dotnet user-secrets set "Email:Enabled" "true" --project P2PToolLibrary.PL
dotnet user-secrets set "Email:Host" "smtp.gmail.com" --project P2PToolLibrary.PL
dotnet user-secrets set "Email:Port" "587" --project P2PToolLibrary.PL
dotnet user-secrets set "Email:UserName" "you@gmail.com" --project P2PToolLibrary.PL
dotnet user-secrets set "Email:Password" "<app password>" --project P2PToolLibrary.PL
dotnet user-secrets set "Email:FromAddress" "you@gmail.com" --project P2PToolLibrary.PL
```

`Email:FromName` defaults to "P2P Tool Library". For Gmail, use an App Password, not the account password.

## Health check and tests

- Open `/health` to check application-to-database connectivity.

## Notes

- Keep the existing MVC views and `wwwroot` assets together; do not remove controllers/services simply because a feature is not currently used by the demo flow.
- `database/schema.sql` is retained as a reference. For normal development startup, use EF Core migrations so the database matches the current model.
# P2P-ASP.NET-Core-MVC
