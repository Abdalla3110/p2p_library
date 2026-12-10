using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class SpecRework : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Disposals");

            migrationBuilder.DropTable(
                name: "ExternalRepairs");

            migrationBuilder.DropTable(
                name: "InventoryAudits");

            migrationBuilder.DropTable(
                name: "TechnicianProfiles");

            migrationBuilder.DropTable(
                name: "MaintenanceRecords");

            migrationBuilder.AddColumn<decimal>(
                name: "DebtBalance",
                table: "Users",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsFrozen",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedValue",
                table: "Tools",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LocationLat",
                table: "Tools",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LocationLong",
                table: "Tools",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "Ratings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "CancellationFeePercent",
                table: "PlatformSettings",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "CancellationGraceHours",
                table: "PlatformSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DebtDeadlineDays",
                table: "PlatformSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "LateFineDay1Amount",
                table: "PlatformSettings",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "LateFineDay2Amount",
                table: "PlatformSettings",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "LateFineWeekAmount",
                table: "PlatformSettings",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "PaymentDeadlineHours",
                table: "PlatformSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OverrideByUserId",
                table: "Handovers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OverrideEvidenceUrl",
                table: "Handovers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OverrideReason",
                table: "Handovers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScannedByRole",
                table: "Handovers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ResolutionAmount",
                table: "Disputes",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResolvedByLibrarianId",
                table: "Disputes",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "DamageReports",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Open",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldDefaultValue: "Submitted");

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolvedAt",
                table: "DamageReports",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CancellationFeeAmount",
                table: "Bookings",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OwnerApprovedAt",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAt",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentDeadlineAt",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "Bookings",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReturnedAt",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DamageReportComments",
                columns: table => new
                {
                    DamageReportCommentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DamageReportId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DamageReportComments", x => x.DamageReportCommentId);
                    table.ForeignKey(
                        name: "FK_DamageReportComments_DamageReports_DamageReportId",
                        column: x => x.DamageReportId,
                        principalTable: "DamageReports",
                        principalColumn: "DamageReportId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DamageReportComments_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Debts",
                columns: table => new
                {
                    DebtId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BookingId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Active"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    DeadlineAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Debts", x => x.DebtId);
                    table.ForeignKey(
                        name: "FK_Debts_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "BookingId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Debts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KycDocuments",
                columns: table => new
                {
                    KycDocumentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    IdCardFrontPath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IdCardBackPath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SelfiePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewedByLibrarianId = table.Column<int>(type: "int", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KycDocuments", x => x.KycDocumentId);
                    table.ForeignKey(
                        name: "FK_KycDocuments_Users_ReviewedByLibrarianId",
                        column: x => x.ReviewedByLibrarianId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.NoAction);
                    table.ForeignKey(
                        name: "FK_KycDocuments_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReviewComplaints",
                columns: table => new
                {
                    ReviewComplaintId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RatingId = table.Column<int>(type: "int", nullable: false),
                    ReporterUserId = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    LibrarianDecision = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DecidedByLibrarianId = table.Column<int>(type: "int", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewComplaints", x => x.ReviewComplaintId);
                    table.ForeignKey(
                        name: "FK_ReviewComplaints_Ratings_RatingId",
                        column: x => x.RatingId,
                        principalTable: "Ratings",
                        principalColumn: "RatingId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReviewComplaints_Users_DecidedByLibrarianId",
                        column: x => x.DecidedByLibrarianId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ReviewComplaints_Users_ReporterUserId",
                        column: x => x.ReporterUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.NoAction);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DamageReportComments_DamageReportId",
                table: "DamageReportComments",
                column: "DamageReportId");

            migrationBuilder.CreateIndex(
                name: "IX_DamageReportComments_UserId",
                table: "DamageReportComments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Debts_BookingId",
                table: "Debts",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Debts_UserId",
                table: "Debts",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_KycDocuments_ReviewedByLibrarianId",
                table: "KycDocuments",
                column: "ReviewedByLibrarianId");

            migrationBuilder.CreateIndex(
                name: "IX_KycDocuments_UserId",
                table: "KycDocuments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewComplaints_DecidedByLibrarianId",
                table: "ReviewComplaints",
                column: "DecidedByLibrarianId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewComplaints_RatingId",
                table: "ReviewComplaints",
                column: "RatingId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewComplaints_ReporterUserId",
                table: "ReviewComplaints",
                column: "ReporterUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DamageReportComments");

            migrationBuilder.DropTable(
                name: "Debts");

            migrationBuilder.DropTable(
                name: "KycDocuments");

            migrationBuilder.DropTable(
                name: "ReviewComplaints");

            migrationBuilder.DropColumn(
                name: "DebtBalance",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsFrozen",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "EstimatedValue",
                table: "Tools");

            migrationBuilder.DropColumn(
                name: "LocationLat",
                table: "Tools");

            migrationBuilder.DropColumn(
                name: "LocationLong",
                table: "Tools");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "Ratings");

            migrationBuilder.DropColumn(
                name: "CancellationFeePercent",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "CancellationGraceHours",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "DebtDeadlineDays",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "LateFineDay1Amount",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "LateFineDay2Amount",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "LateFineWeekAmount",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "PaymentDeadlineHours",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "OverrideByUserId",
                table: "Handovers");

            migrationBuilder.DropColumn(
                name: "OverrideEvidenceUrl",
                table: "Handovers");

            migrationBuilder.DropColumn(
                name: "OverrideReason",
                table: "Handovers");

            migrationBuilder.DropColumn(
                name: "ScannedByRole",
                table: "Handovers");

            migrationBuilder.DropColumn(
                name: "ResolutionAmount",
                table: "Disputes");

            migrationBuilder.DropColumn(
                name: "ResolvedByLibrarianId",
                table: "Disputes");

            migrationBuilder.DropColumn(
                name: "ResolvedAt",
                table: "DamageReports");

            migrationBuilder.DropColumn(
                name: "CancellationFeeAmount",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "OwnerApprovedAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PaidAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PaymentDeadlineAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "ReturnedAt",
                table: "Bookings");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "DamageReports",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Submitted",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldDefaultValue: "Open");

            migrationBuilder.CreateTable(
                name: "Disposals",
                columns: table => new
                {
                    DisposalId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApprovedByUserId = table.Column<int>(type: "int", nullable: true),
                    ToolId = table.Column<int>(type: "int", nullable: false),
                    CancelFutureBookings = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    DisposedAt = table.Column<DateOnly>(type: "date", nullable: true),
                    Photos = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ReasonDescription = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecycleCenter = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Disposal__206044232569FE92", x => x.DisposalId);
                    table.ForeignKey(
                        name: "FK_Disposals_Approver",
                        column: x => x.ApprovedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_Disposals_Tool",
                        column: x => x.ToolId,
                        principalTable: "Tools",
                        principalColumn: "ToolId");
                });

            migrationBuilder.CreateTable(
                name: "InventoryAudits",
                columns: table => new
                {
                    AuditId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerUserId = table.Column<int>(type: "int", nullable: false),
                    ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                    ToolId = table.Column<int>(type: "int", nullable: false),
                    ZoneId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    DatePaperPhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReviewDecision = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    ToolPhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Inventor__A17F23988971B1E5", x => x.AuditId);
                    table.ForeignKey(
                        name: "FK_Audits_Owner",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_Audits_Reviewer",
                        column: x => x.ReviewedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_Audits_Tool",
                        column: x => x.ToolId,
                        principalTable: "Tools",
                        principalColumn: "ToolId");
                    table.ForeignKey(
                        name: "FK_Audits_Zone",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "ZoneId");
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceRecords",
                columns: table => new
                {
                    MaintenanceId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TechnicianUserId = table.Column<int>(type: "int", nullable: true),
                    ToolId = table.Column<int>(type: "int", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DurationHours = table.Column<decimal>(type: "decimal(6,2)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ScheduledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Scheduled"),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Maintena__E60542D5D77CA1BD", x => x.MaintenanceId);
                    table.ForeignKey(
                        name: "FK_Maintenance_Tech",
                        column: x => x.TechnicianUserId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_Maintenance_Tool",
                        column: x => x.ToolId,
                        principalTable: "Tools",
                        principalColumn: "ToolId");
                });

            migrationBuilder.CreateTable(
                name: "TechnicianProfiles",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    AssignedZoneIds = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AvgRepairTimeDays = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    Bio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OpenTasksCount = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Specializations = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SuccessRate = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    ToolsRepairedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Technici__1788CC4C85D5E2CE", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_TechProfiles_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "ExternalRepairs",
                columns: table => new
                {
                    ExternalRepairId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaintenanceRecordId = table.Column<int>(type: "int", nullable: true),
                    ToolId = table.Column<int>(type: "int", nullable: false),
                    ActualReturnAt = table.Column<DateOnly>(type: "date", nullable: true),
                    Cost = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    ExpectedReturnAt = table.Column<DateOnly>(type: "date", nullable: true),
                    InvoiceUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProblemDescription = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RepairCenterName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SentAt = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Inspecting")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__External__7D8FAB86F0CB7F4A", x => x.ExternalRepairId);
                    table.ForeignKey(
                        name: "FK_ExtRepairs_Maint",
                        column: x => x.MaintenanceRecordId,
                        principalTable: "MaintenanceRecords",
                        principalColumn: "MaintenanceId");
                    table.ForeignKey(
                        name: "FK_ExtRepairs_Tool",
                        column: x => x.ToolId,
                        principalTable: "Tools",
                        principalColumn: "ToolId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Disposals_ApprovedByUserId",
                table: "Disposals",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Disposals_ToolId",
                table: "Disposals",
                column: "ToolId");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalRepairs_MaintenanceRecordId",
                table: "ExternalRepairs",
                column: "MaintenanceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalRepairs_ToolId",
                table: "ExternalRepairs",
                column: "ToolId");

            migrationBuilder.CreateIndex(
                name: "IX_Audits_Status",
                table: "InventoryAudits",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAudits_OwnerUserId",
                table: "InventoryAudits",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAudits_ReviewedByUserId",
                table: "InventoryAudits",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAudits_ToolId",
                table: "InventoryAudits",
                column: "ToolId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAudits_ZoneId",
                table: "InventoryAudits",
                column: "ZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_Tool",
                table: "MaintenanceRecords",
                column: "ToolId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_TechnicianUserId",
                table: "MaintenanceRecords",
                column: "TechnicianUserId");
        }
    }
}
