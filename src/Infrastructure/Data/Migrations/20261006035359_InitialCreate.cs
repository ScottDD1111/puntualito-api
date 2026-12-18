using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanArchitecture.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeviceRawLogs",
                columns: table => new
                {
                    DeviceRawLogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceSerialNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TableType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RawBody = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RecordCount = table.Column<int>(type: "int", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClockSkewSeconds = table.Column<int>(type: "int", nullable: true),
                    Processed = table.Column<bool>(type: "bit", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProcessedCount = table.Column<int>(type: "int", nullable: false),
                    ErrorCount = table.Column<int>(type: "int", nullable: false),
                    ErrorDetails = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceRawLogs", x => x.DeviceRawLogId);
                });

            migrationBuilder.CreateTable(
                name: "DirtySummaries",
                columns: table => new
                {
                    DirtySummaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DirtySummaries", x => x.DirtySummaryId);
                });

            migrationBuilder.CreateTable(
                name: "Modes",
                columns: table => new
                {
                    ModeId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModeKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequiredCapabilities = table.Column<string>(type: "text", nullable: false),
                    IsSystemMode = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Modes", x => x.ModeId);
                    table.UniqueConstraint("AK_Modes_ModeKey", x => x.ModeKey);
                });

            migrationBuilder.CreateTable(
                name: "PermissionCategories",
                columns: table => new
                {
                    CategoryId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PermissionCategories", x => x.CategoryId);
                });

            migrationBuilder.CreateTable(
                name: "Scopes",
                columns: table => new
                {
                    ScopeId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScopeKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    HierarchyLevel = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Scopes", x => x.ScopeId);
                });

            migrationBuilder.CreateTable(
                name: "Tenants",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Industry = table.Column<int>(type: "int", maxLength: 50, nullable: false, defaultValue: 7),
                    Timezone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "UTC"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    RadiusMeters = table.Column<int>(type: "int", nullable: true),
                    MaxUsers = table.Column<int>(type: "int", nullable: false),
                    MaxPersons = table.Column<int>(type: "int", nullable: false),
                    OvertimeAutoApproveThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    OvertimeEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    OvertimeRoundingMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    OvertimeRoundingMode = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    OvertimeMinimumMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    OvertimeRequiresApproval = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    OvertimePaymentMode = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    LaborCostsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    FacialRecognitionEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SupervisorModeEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    BiometricDevicesEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    OvertimeApprovalWorkflowEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DirectorRoleEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PublicApiEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.TenantId);
                });

            migrationBuilder.CreateTable(
                name: "UnmatchedDeviceLogs",
                columns: table => new
                {
                    UnmatchedDeviceLogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceSerialNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Pin = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DeviceTimestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RawLine = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Resolved = table.Column<bool>(type: "bit", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnmatchedDeviceLogs", x => x.UnmatchedDeviceLogId);
                });

            migrationBuilder.CreateTable(
                name: "Devices",
                columns: table => new
                {
                    DeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhysicalDeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DeviceType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequiresBiometric = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SupportsOffline = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LastSeen = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CurrentVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    AssignedPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Platform = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    GeoLat = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    GeoLng = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    ApiKey = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Timezone = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastSyncAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClockSkewSeconds = table.Column<int>(type: "int", nullable: true),
                    ClockSkewDetected = table.Column<bool>(type: "bit", nullable: false),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.DeviceId);
                    table.UniqueConstraint("AK_Devices_PhysicalDeviceId", x => x.PhysicalDeviceId);
                    table.ForeignKey(
                        name: "FK_Devices_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeCategories",
                columns: table => new
                {
                    EmployeeCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Level = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeCategories", x => x.EmployeeCategoryId);
                    table.ForeignKey(
                        name: "FK_EmployeeCategories_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Files",
                columns: table => new
                {
                    FileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    FilePath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    FileCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RelatedEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedEntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Files", x => x.FileId);
                    table.ForeignKey(
                        name: "FK_Files_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroupTypeDefinitions",
                columns: table => new
                {
                    GroupTypeDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TypeKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, defaultValue: "#3B82F6"),
                    Icon = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: "users"),
                    IsSystemDefault = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupTypeDefinitions", x => x.GroupTypeDefinitionId);
                    table.ForeignKey(
                        name: "FK_GroupTypeDefinitions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    PermissionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PermissionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    ScopeId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystemPermission = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.PermissionId);
                    table.ForeignKey(
                        name: "FK_Permissions_PermissionCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "PermissionCategories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Permissions_Scopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "Scopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Permissions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ShiftTemplates",
                columns: table => new
                {
                    ShiftTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    GraceMinutesEarly = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    GraceMinutesLate = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    BreakMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsFlexible = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MinHoursRequired = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    RateMultiplier = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 1.0m),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftTemplates", x => x.ShiftTemplateId);
                    table.ForeignKey(
                        name: "FK_ShiftTemplates_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantApiKeys",
                columns: table => new
                {
                    TenantApiKeyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KeyHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    KeyPrefix = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Scopes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AllowedIps = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastUsedIp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantApiKeys", x => x.TenantApiKeyId);
                    table.ForeignKey(
                        name: "FK_TenantApiKeys_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantBiometricSettings",
                columns: table => new
                {
                    SettingId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacialRecognitionThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0.75m),
                    DeviceBiometricThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0.80m),
                    PinFallbackEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequirePhotoEvidence = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AllowCustomThresholdsByPerson = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MinAllowedThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0.50m),
                    MaxAllowedThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0.95m),
                    BiometricRetryLimit = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantBiometricSettings", x => x.SettingId);
                    table.ForeignKey(
                        name: "FK_TenantBiometricSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantGeolocationSettings",
                columns: table => new
                {
                    SettingId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultRadiusMeters = table.Column<int>(type: "int", nullable: false, defaultValue: 500),
                    AllowCustomRadiusByGroup = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StrictValidation = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RequireGeoValidation = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MinAllowedRadius = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    MaxAllowedRadius = table.Column<int>(type: "int", nullable: false, defaultValue: 2000),
                    GeoAccuracyThreshold = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 250.00m),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantGeolocationSettings", x => x.SettingId);
                    table.ForeignKey(
                        name: "FK_TenantGeolocationSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantModes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModeId = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantModes", x => x.Id);
                    table.UniqueConstraint("AK_TenantModes_TenantId_ModeId", x => new { x.TenantId, x.ModeId });
                    table.ForeignKey(
                        name: "FK_TenantModes_Modes_ModeId",
                        column: x => x.ModeId,
                        principalTable: "Modes",
                        principalColumn: "ModeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantModes_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyUsageLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantApiKeyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResponseTimeMs = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyUsageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiKeyUsageLogs_TenantApiKeys_TenantApiKeyId",
                        column: x => x.TenantApiKeyId,
                        principalTable: "TenantApiKeys",
                        principalColumn: "TenantApiKeyId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantModeSettings",
                columns: table => new
                {
                    SettingId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModeId = table.Column<int>(type: "int", nullable: false),
                    MaxGroupSize = table.Column<int>(type: "int", nullable: true),
                    AutoConfirmThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    OfflineCapabilityEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SyncFrequencyMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    EvidenceRetentionDays = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    CustomConfiguration = table.Column<string>(type: "text", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantModeSettings", x => x.SettingId);
                    table.ForeignKey(
                        name: "FK_TenantModeSettings_Modes_ModeId",
                        column: x => x.ModeId,
                        principalTable: "Modes",
                        principalColumn: "ModeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantModeSettings_TenantModes_TenantId_ModeId",
                        columns: x => new { x.TenantId, x.ModeId },
                        principalTable: "TenantModes",
                        principalColumns: new[] { "TenantId", "ModeId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantModeSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ActivationCodes",
                columns: table => new
                {
                    ActivationCodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Invalidated = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivationCodes", x => x.ActivationCodeId);
                });

            migrationBuilder.CreateTable(
                name: "Attendances",
                columns: table => new
                {
                    AttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientGeneratedId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MarkedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PhysicalDeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModeId = table.Column<int>(type: "int", nullable: false),
                    AttendanceType = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    AuthenticationMethod = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GeoLat = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: false),
                    GeoLng = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: false),
                    GeoAccuracy = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    IsGeoValid = table.Column<bool>(type: "bit", nullable: false),
                    GeoRadiusUsed = table.Column<int>(type: "int", nullable: false),
                    GeoDistanceMeters = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    BiometricConfidence = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    BiometricThresholdUsed = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    BiometricPassed = table.Column<bool>(type: "bit", nullable: false),
                    EvidenceFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletionReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DeletedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequiresApproval = table.Column<bool>(type: "bit", nullable: false),
                    ApprovalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovalNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DeviceLogHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DeviceLocalTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attendances", x => x.AttendanceId);
                    table.ForeignKey(
                        name: "FK_Attendances_Devices_PhysicalDeviceId",
                        column: x => x.PhysicalDeviceId,
                        principalTable: "Devices",
                        principalColumn: "PhysicalDeviceId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Attendances_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceValidations",
                columns: table => new
                {
                    ValidationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValidationType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsValid = table.Column<bool>(type: "bit", nullable: false),
                    ValidationMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ValidationScore = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    ValidationDetails = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceValidations", x => x.ValidationId);
                    table.ForeignKey(
                        name: "FK_AttendanceValidations_Attendances_AttendanceId",
                        column: x => x.AttendanceId,
                        principalTable: "Attendances",
                        principalColumn: "AttendanceId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AttendanceValidations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceStates",
                columns: table => new
                {
                    StateId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentState = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "OUT"),
                    LastUpdate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SessionCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalWorkedMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastCheckInTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastCheckOutTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceStates", x => x.StateId);
                    table.ForeignKey(
                        name: "FK_AttendanceStates_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    LogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LogLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    AdditionalData = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.LogId);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DailyAttendanceSummaries",
                columns: table => new
                {
                    DailyAttendanceSummaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ResolvedShiftTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExpectedStartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    ExpectedEndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    IsScheduledToWork = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SnapshotGraceMinutesEarly = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SnapshotGraceMinutesLate = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SnapshotBreakMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SnapshotRateMultiplier = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 1.0m),
                    SnapshotIsFlexible = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SnapshotMinHoursRequired = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    SnapshotCrossesMidnight = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ActualStartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    ActualEndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    SnappedStartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    SnappedEndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    MinutesRegular = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesOvertimePre = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesOvertimePost = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesWorked = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesOvertime = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesOvertimePayable = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesOvertimeApproved = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesLate = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinutesEarly = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsCheckOutMissing = table.Column<bool>(type: "bit", nullable: false),
                    WasAbsent = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    WasOnTime = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    WasLate = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    WasExcused = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasPendingOvertimeApproval = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    OvertimeBelowMinimumThreshold = table.Column<bool>(type: "bit", nullable: false),
                    OvertimeApproved = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    OvertimeApprovedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OvertimeApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OvertimeApprovalNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ResolutionSource = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SourceAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyAttendanceSummaries", x => x.DailyAttendanceSummaryId);
                    table.ForeignKey(
                        name: "FK_DailyAttendanceSummaries_ShiftTemplates_ResolvedShiftTemplateId",
                        column: x => x.ResolvedShiftTemplateId,
                        principalTable: "ShiftTemplates",
                        principalColumn: "ShiftTemplateId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DailyAttendanceSummaries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroupLocations",
                columns: table => new
                {
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: false),
                    Longitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: false),
                    RadiusMeters = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupLocations", x => x.LocationId);
                    table.ForeignKey(
                        name: "FK_GroupLocations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Groups",
                columns: table => new
                {
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    GroupTypeDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DirectorPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeaderPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModeKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Groups", x => x.GroupId);
                    table.ForeignKey(
                        name: "FK_Groups_GroupTypeDefinitions_GroupTypeDefinitionId",
                        column: x => x.GroupTypeDefinitionId,
                        principalTable: "GroupTypeDefinitions",
                        principalColumn: "GroupTypeDefinitionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Groups_Groups_ParentGroupId",
                        column: x => x.ParentGroupId,
                        principalTable: "Groups",
                        principalColumn: "GroupId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Groups_Modes_ModeKey",
                        column: x => x.ModeKey,
                        principalTable: "Modes",
                        principalColumn: "ModeKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Groups_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Personas",
                columns: table => new
                {
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExternalId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    EmployeeNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DocumentNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Position = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PhoneNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ManagerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Department = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CostCenter = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EmploymentType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "FULL_TIME"),
                    EmployeeCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TerminationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Locale = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "es-AR"),
                    Timezone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "America/Argentina/Buenos_Aires"),
                    HasCredentials = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Username = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PasswordSalt = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CanMarkOwnAttendance = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasMobileAccess = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeviceAssignedId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ConfigurationSent = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    EnrollmentStatus = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ProfilePhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThumbnailUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PhotoFileHash = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EnrollmentMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EnrolledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EnrolledBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PinCode = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Metadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Personas", x => x.PersonaId);
                    table.ForeignKey(
                        name: "FK_Personas_Devices_DeviceAssignedId",
                        column: x => x.DeviceAssignedId,
                        principalTable: "Devices",
                        principalColumn: "PhysicalDeviceId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Personas_EmployeeCategories_EmployeeCategoryId",
                        column: x => x.EmployeeCategoryId,
                        principalTable: "EmployeeCategories",
                        principalColumn: "EmployeeCategoryId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Personas_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "GroupId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Personas_Personas_EnrolledBy",
                        column: x => x.EnrolledBy,
                        principalTable: "Personas",
                        principalColumn: "PersonaId");
                    table.ForeignKey(
                        name: "FK_Personas_Personas_ManagerId",
                        column: x => x.ManagerId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Personas_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HourlyRates",
                columns: table => new
                {
                    HourlyRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EmployeeCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RateType = table.Column<int>(type: "int", nullable: false),
                    RatePerHour = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    OvertimeAfterMinutes = table.Column<int>(type: "int", nullable: true),
                    OvertimeMultiplier = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HourlyRates", x => x.HourlyRateId);
                    table.ForeignKey(
                        name: "FK_HourlyRates_EmployeeCategories_EmployeeCategoryId",
                        column: x => x.EmployeeCategoryId,
                        principalTable: "EmployeeCategories",
                        principalColumn: "EmployeeCategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HourlyRates_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "GroupId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HourlyRates_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HourlyRates_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LeaveRequests",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LeaveType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ApprovalComments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EvidenceFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveRequests", x => x.RequestId);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Files_EvidenceFileId",
                        column: x => x.EvidenceFileId,
                        principalTable: "Files",
                        principalColumn: "FileId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Personas_ApprovedByPersonaId",
                        column: x => x.ApprovedByPersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Personas_RequestedByPersonaId",
                        column: x => x.RequestedByPersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonAuthMethods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AuthData = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LastUsed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LockedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonAuthMethods", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PersonAuthMethods_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PersonAuthMethods_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonBiometricSettings",
                columns: table => new
                {
                    SettingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomFacialThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    CustomDeviceBiometricThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    RequireHighConfidence = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AllowFallbackToPin = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MaxDailyFailedAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    BiometricTemplate = table.Column<string>(type: "text", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonBiometricSettings", x => x.SettingId);
                    table.ForeignKey(
                        name: "FK_PersonBiometricSettings_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PersonBiometricSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Capabilities = table.Column<string>(type: "TEXT", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RoleLevel = table.Column<int>(type: "int", nullable: false, defaultValue: 999),
                    TenantScope = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Tenant"),
                    IsSystemRole = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsCustomRole = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedByRoleKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.RoleId);
                    table.UniqueConstraint("AK_Roles_RoleKey", x => x.RoleKey);
                    table.ForeignKey(
                        name: "FK_Roles_Personas_CreatedByPersonaId",
                        column: x => x.CreatedByPersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Roles_Roles_CreatedByRoleKey",
                        column: x => x.CreatedByRoleKey,
                        principalTable: "Roles",
                        principalColumn: "RoleKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Roles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleAssignments",
                columns: table => new
                {
                    ScheduleAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleAssignments", x => x.ScheduleAssignmentId);
                    table.CheckConstraint("CK_ScheduleAssignment_GroupOrPersona", "([GroupId] IS NOT NULL AND [PersonaId] IS NULL) OR ([GroupId] IS NULL AND [PersonaId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ScheduleAssignments_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "GroupId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleAssignments_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleAssignments_ShiftTemplates_ShiftTemplateId",
                        column: x => x.ShiftTemplateId,
                        principalTable: "ShiftTemplates",
                        principalColumn: "ShiftTemplateId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleAssignments_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkSchedules",
                columns: table => new
                {
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkSchedules", x => x.ScheduleId);
                    table.ForeignKey(
                        name: "FK_WorkSchedules_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WorkSchedules_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonaRoles",
                columns: table => new
                {
                    PersonaRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AssignedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonaRoles", x => x.PersonaRoleId);
                    table.ForeignKey(
                        name: "FK_PersonaRoles_Personas_PersonaId",
                        column: x => x.PersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PersonaRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoleHierarchies",
                columns: table => new
                {
                    ParentRoleKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ChildRoleKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedByPersonaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleHierarchies", x => new { x.ParentRoleKey, x.ChildRoleKey });
                    table.ForeignKey(
                        name: "FK_RoleHierarchies_Personas_CreatedByPersonaId",
                        column: x => x.CreatedByPersonaId,
                        principalTable: "Personas",
                        principalColumn: "PersonaId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RoleHierarchies_Roles_ChildRoleKey",
                        column: x => x.ChildRoleKey,
                        principalTable: "Roles",
                        principalColumn: "RoleKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleHierarchies_Roles_ParentRoleKey",
                        column: x => x.ParentRoleKey,
                        principalTable: "Roles",
                        principalColumn: "RoleKey",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RolePermissionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    ScopeId = table.Column<int>(type: "int", nullable: false),
                    PermissionEffect = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.RolePermissionId);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "PermissionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Scopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "Scopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserCreationRules",
                columns: table => new
                {
                    RuleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreatorRoleId = table.Column<int>(type: "int", nullable: false),
                    TargetRoleId = table.Column<int>(type: "int", nullable: false),
                    ScopeId = table.Column<int>(type: "int", nullable: false),
                    PermissionEffect = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Archived = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserCreationRules", x => x.RuleId);
                    table.ForeignKey(
                        name: "FK_UserCreationRules_Roles_CreatorRoleId",
                        column: x => x.CreatorRoleId,
                        principalTable: "Roles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserCreationRules_Roles_TargetRoleId",
                        column: x => x.TargetRoleId,
                        principalTable: "Roles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserCreationRules_Scopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "Scopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActivationCodes_Code",
                table: "ActivationCodes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActivationCodes_PersonaId",
                table: "ActivationCodes",
                column: "PersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_TenantApiKeyId",
                table: "ApiKeyUsageLogs",
                column: "TenantApiKeyId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_Persona_Timestamp",
                table: "Attendances",
                columns: new[] { "PersonaId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_Status_Group",
                table: "Attendances",
                columns: new[] { "Status", "GroupId" },
                filter: "[Status] = 6");

            migrationBuilder.CreateIndex(
                name: "IX_Attendances_ApprovedByPersonaId",
                table: "Attendances",
                column: "ApprovedByPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendances_GroupId",
                table: "Attendances",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendances_MarkedByPersonaId",
                table: "Attendances",
                column: "MarkedByPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendances_PhysicalDeviceId",
                table: "Attendances",
                column: "PhysicalDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_Attendances_TenantId",
                table: "Attendances",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceStates_PersonaId",
                table: "AttendanceStates",
                column: "PersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceStates_PersonaId_WorkDate",
                table: "AttendanceStates",
                columns: new[] { "PersonaId", "WorkDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceStates_TenantId",
                table: "AttendanceStates",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceStates_WorkDate",
                table: "AttendanceStates",
                column: "WorkDate");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceValidations_AttendanceId",
                table: "AttendanceValidations",
                column: "AttendanceId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceValidations_IsValid",
                table: "AttendanceValidations",
                column: "IsValid");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceValidations_TenantId",
                table: "AttendanceValidations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceValidations_ValidationType",
                table: "AttendanceValidations",
                column: "ValidationType");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EventType_Time",
                table: "AuditLogs",
                columns: new[] { "EventType", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_PersonaId_Timestamp",
                table: "AuditLogs",
                columns: new[] { "PersonaId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Success_Level",
                table: "AuditLogs",
                columns: new[] { "Success", "LogLevel" },
                filter: "[Success] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Tenant_Level_Time",
                table: "AuditLogs",
                columns: new[] { "TenantId", "LogLevel", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_Action",
                table: "AuditLogs",
                columns: new[] { "TenantId", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_Timestamp",
                table: "AuditLogs",
                columns: new[] { "TenantId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyAttendanceSummaries_ResolvedShiftTemplateId",
                table: "DailyAttendanceSummaries",
                column: "ResolvedShiftTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_DailyAttendanceSummary_Persona_Date",
                table: "DailyAttendanceSummaries",
                columns: new[] { "PersonaId", "WorkDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyAttendanceSummary_Tenant_Date_Absent",
                table: "DailyAttendanceSummaries",
                columns: new[] { "TenantId", "WorkDate", "WasAbsent" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyAttendanceSummary_Tenant_Date_Late",
                table: "DailyAttendanceSummaries",
                columns: new[] { "TenantId", "WorkDate", "WasLate" });

            migrationBuilder.CreateIndex(
                name: "IX_Devices_AssignedPersonaId",
                table: "Devices",
                column: "AssignedPersonaId",
                unique: true,
                filter: "[AssignedPersonaId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Devices_PhysicalDeviceId",
                table: "Devices",
                column: "PhysicalDeviceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_TenantId_Name",
                table: "Devices",
                columns: new[] { "TenantId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeCategories_Tenant_Code",
                table: "EmployeeCategories",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_RelatedEntityId_RelatedEntityType",
                table: "Files",
                columns: new[] { "RelatedEntityId", "RelatedEntityType" });

            migrationBuilder.CreateIndex(
                name: "IX_Files_StoredFileName",
                table: "Files",
                column: "StoredFileName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_TenantId_FileCategory",
                table: "Files",
                columns: new[] { "TenantId", "FileCategory" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupLocations_GroupId",
                table: "GroupLocations",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupLocations_TenantId_GroupId_Name",
                table: "GroupLocations",
                columns: new[] { "TenantId", "GroupId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Groups_DirectorPersonaId",
                table: "Groups",
                column: "DirectorPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_GroupTypeDefinitionId",
                table: "Groups",
                column: "GroupTypeDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_LeaderPersonaId",
                table: "Groups",
                column: "LeaderPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_ModeKey",
                table: "Groups",
                column: "ModeKey");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_ParentGroupId",
                table: "Groups",
                column: "ParentGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Groups_TenantId_GroupTypeDefinitionId",
                table: "Groups",
                columns: new[] { "TenantId", "GroupTypeDefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Groups_TenantId_IsActive",
                table: "Groups",
                columns: new[] { "TenantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupTypeDefinitions_TenantId_IsActive",
                table: "GroupTypeDefinitions",
                columns: new[] { "TenantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupTypeDefinitions_TenantId_TypeKey",
                table: "GroupTypeDefinitions",
                columns: new[] { "TenantId", "TypeKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_HourlyRates_Category_RateType_Effective",
                table: "HourlyRates",
                columns: new[] { "EmployeeCategoryId", "RateType", "EffectiveFrom", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_HourlyRates_Group_RateType_Effective",
                table: "HourlyRates",
                columns: new[] { "GroupId", "RateType", "EffectiveFrom", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_HourlyRates_Persona_RateType_Effective",
                table: "HourlyRates",
                columns: new[] { "PersonaId", "RateType", "EffectiveFrom", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_HourlyRates_Tenant_RateType_Effective",
                table: "HourlyRates",
                columns: new[] { "TenantId", "RateType", "EffectiveFrom", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_ApprovedByPersonaId",
                table: "LeaveRequests",
                column: "ApprovedByPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_EvidenceFileId",
                table: "LeaveRequests",
                column: "EvidenceFileId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_PersonaId",
                table: "LeaveRequests",
                column: "PersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_RequestedByPersonaId",
                table: "LeaveRequests",
                column: "RequestedByPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_TenantId_PersonaId_StartDate",
                table: "LeaveRequests",
                columns: new[] { "TenantId", "PersonaId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_TenantId_Status",
                table: "LeaveRequests",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Modes_ModeKey",
                table: "Modes",
                column: "ModeKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PermissionCategories_CategoryKey",
                table: "PermissionCategories",
                column: "CategoryKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_CategoryId",
                table: "Permissions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_IsSystemPermission",
                table: "Permissions",
                column: "IsSystemPermission");

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_ScopeId",
                table: "Permissions",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_TenantId_PermissionKey",
                table: "Permissions",
                columns: new[] { "TenantId", "PermissionKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PersonaRoles_ExpiresAt",
                table: "PersonaRoles",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_PersonaRoles_IsActive",
                table: "PersonaRoles",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_PersonaRoles_PersonaId",
                table: "PersonaRoles",
                column: "PersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonaRoles_PersonaId_RoleId",
                table: "PersonaRoles",
                columns: new[] { "PersonaId", "RoleId" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PersonaRoles_RoleId",
                table: "PersonaRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_DeviceAssignedId",
                table: "Personas",
                column: "DeviceAssignedId",
                unique: true,
                filter: "[DeviceAssignedId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_EmployeeCategoryId",
                table: "Personas",
                column: "EmployeeCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_EnrolledBy",
                table: "Personas",
                column: "EnrolledBy");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_EnrollmentStatus",
                table: "Personas",
                column: "EnrollmentStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_GroupId",
                table: "Personas",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_ManagerId",
                table: "Personas",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_DocumentNumber",
                table: "Personas",
                columns: new[] { "TenantId", "DocumentNumber" },
                unique: true,
                filter: "[DocumentNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_Email",
                table: "Personas",
                columns: new[] { "TenantId", "Email" },
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_EmployeeNumber",
                table: "Personas",
                columns: new[] { "TenantId", "EmployeeNumber" },
                unique: true,
                filter: "[EmployeeNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_ExternalId",
                table: "Personas",
                columns: new[] { "TenantId", "ExternalId" },
                unique: true,
                filter: "[ExternalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_GroupId",
                table: "Personas",
                columns: new[] { "TenantId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_IsActive",
                table: "Personas",
                columns: new[] { "TenantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Personas_TenantId_Username",
                table: "Personas",
                columns: new[] { "TenantId", "Username" },
                unique: true,
                filter: "[Username] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PersonAuthMethods_PersonaId_AuthMethod",
                table: "PersonAuthMethods",
                columns: new[] { "PersonaId", "AuthMethod" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonAuthMethods_TenantId",
                table: "PersonAuthMethods",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonBiometricSettings_PersonaId",
                table: "PersonBiometricSettings",
                column: "PersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonBiometricSettings_TenantId_PersonaId",
                table: "PersonBiometricSettings",
                columns: new[] { "TenantId", "PersonaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleHierarchies_ChildRoleKey",
                table: "RoleHierarchies",
                column: "ChildRoleKey");

            migrationBuilder.CreateIndex(
                name: "IX_RoleHierarchies_CreatedByPersonaId",
                table: "RoleHierarchies",
                column: "CreatedByPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleHierarchies_ParentRoleKey",
                table: "RoleHierarchies",
                column: "ParentRoleKey");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                table: "RolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_Priority",
                table: "RolePermissions",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId",
                table: "RolePermissions",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_PermissionId_ScopeId",
                table: "RolePermissions",
                columns: new[] { "RoleId", "PermissionId", "ScopeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_ScopeId",
                table: "RolePermissions",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_CreatedByPersonaId",
                table: "Roles",
                column: "CreatedByPersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_CreatedByRoleKey",
                table: "Roles",
                column: "CreatedByRoleKey");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_ExpiresAt",
                table: "Roles",
                column: "ExpiresAt",
                filter: "[ExpiresAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_IsCustomRole",
                table: "Roles",
                column: "IsCustomRole");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_RoleKey_System",
                table: "Roles",
                column: "RoleKey",
                unique: true,
                filter: "[TenantId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_RoleLevel",
                table: "Roles",
                column: "RoleLevel");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_TenantId",
                table: "Roles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_TenantId_RoleKey_Custom",
                table: "Roles",
                columns: new[] { "TenantId", "RoleKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAssignments_Group_Day_Effective",
                table: "ScheduleAssignments",
                columns: new[] { "GroupId", "DayOfWeek", "EffectiveFrom", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAssignments_Persona_Day_Effective",
                table: "ScheduleAssignments",
                columns: new[] { "PersonaId", "DayOfWeek", "EffectiveFrom", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAssignments_ShiftTemplateId",
                table: "ScheduleAssignments",
                column: "ShiftTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAssignments_TenantId_IsActive",
                table: "ScheduleAssignments",
                columns: new[] { "TenantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Scopes_HierarchyLevel",
                table: "Scopes",
                column: "HierarchyLevel");

            migrationBuilder.CreateIndex(
                name: "IX_Scopes_ScopeKey",
                table: "Scopes",
                column: "ScopeKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShiftTemplates_TenantId_Code",
                table: "ShiftTemplates",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShiftTemplates_TenantId_IsActive",
                table: "ShiftTemplates",
                columns: new[] { "TenantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantApiKeys_TenantId",
                table: "TenantApiKeys",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantBiometricSettings_TenantId",
                table: "TenantBiometricSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantGeolocationSettings_TenantId",
                table: "TenantGeolocationSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantModes_ModeId",
                table: "TenantModes",
                column: "ModeId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantModes_TenantId_ModeId",
                table: "TenantModes",
                columns: new[] { "TenantId", "ModeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantModeSettings_ModeId",
                table: "TenantModeSettings",
                column: "ModeId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantModeSettings_TenantId_ModeId",
                table: "TenantModeSettings",
                columns: new[] { "TenantId", "ModeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_TenantCode",
                table: "Tenants",
                column: "TenantCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserCreationRules_CreatorRoleId",
                table: "UserCreationRules",
                column: "CreatorRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_UserCreationRules_CreatorRoleId_TargetRoleId_ScopeId",
                table: "UserCreationRules",
                columns: new[] { "CreatorRoleId", "TargetRoleId", "ScopeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserCreationRules_ScopeId",
                table: "UserCreationRules",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserCreationRules_TargetRoleId",
                table: "UserCreationRules",
                column: "TargetRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSchedules_DayOfWeek",
                table: "WorkSchedules",
                column: "DayOfWeek");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSchedules_IsActive",
                table: "WorkSchedules",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSchedules_PersonaId",
                table: "WorkSchedules",
                column: "PersonaId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSchedules_PersonaId_DayOfWeek_IsActive",
                table: "WorkSchedules",
                columns: new[] { "PersonaId", "DayOfWeek", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkSchedules_TenantId",
                table: "WorkSchedules",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_ActivationCodes_Personas_PersonaId",
                table: "ActivationCodes",
                column: "PersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Groups_GroupId",
                table: "Attendances",
                column: "GroupId",
                principalTable: "Groups",
                principalColumn: "GroupId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Personas_ApprovedByPersonaId",
                table: "Attendances",
                column: "ApprovedByPersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId");

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Personas_MarkedByPersonaId",
                table: "Attendances",
                column: "MarkedByPersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Attendances_Personas_PersonaId",
                table: "Attendances",
                column: "PersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceStates_Personas_PersonaId",
                table: "AttendanceStates",
                column: "PersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_Personas_PersonaId",
                table: "AuditLogs",
                column: "PersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_DailyAttendanceSummaries_Personas_PersonaId",
                table: "DailyAttendanceSummaries",
                column: "PersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GroupLocations_Groups_GroupId",
                table: "GroupLocations",
                column: "GroupId",
                principalTable: "Groups",
                principalColumn: "GroupId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Groups_Personas_DirectorPersonaId",
                table: "Groups",
                column: "DirectorPersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Groups_Personas_LeaderPersonaId",
                table: "Groups",
                column: "LeaderPersonaId",
                principalTable: "Personas",
                principalColumn: "PersonaId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Groups_Personas_DirectorPersonaId",
                table: "Groups");

            migrationBuilder.DropForeignKey(
                name: "FK_Groups_Personas_LeaderPersonaId",
                table: "Groups");

            migrationBuilder.DropTable(
                name: "ActivationCodes");

            migrationBuilder.DropTable(
                name: "ApiKeyUsageLogs");

            migrationBuilder.DropTable(
                name: "AttendanceStates");

            migrationBuilder.DropTable(
                name: "AttendanceValidations");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "DailyAttendanceSummaries");

            migrationBuilder.DropTable(
                name: "DeviceRawLogs");

            migrationBuilder.DropTable(
                name: "DirtySummaries");

            migrationBuilder.DropTable(
                name: "GroupLocations");

            migrationBuilder.DropTable(
                name: "HourlyRates");

            migrationBuilder.DropTable(
                name: "LeaveRequests");

            migrationBuilder.DropTable(
                name: "PersonaRoles");

            migrationBuilder.DropTable(
                name: "PersonAuthMethods");

            migrationBuilder.DropTable(
                name: "PersonBiometricSettings");

            migrationBuilder.DropTable(
                name: "RoleHierarchies");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "ScheduleAssignments");

            migrationBuilder.DropTable(
                name: "TenantBiometricSettings");

            migrationBuilder.DropTable(
                name: "TenantGeolocationSettings");

            migrationBuilder.DropTable(
                name: "TenantModeSettings");

            migrationBuilder.DropTable(
                name: "UnmatchedDeviceLogs");

            migrationBuilder.DropTable(
                name: "UserCreationRules");

            migrationBuilder.DropTable(
                name: "WorkSchedules");

            migrationBuilder.DropTable(
                name: "TenantApiKeys");

            migrationBuilder.DropTable(
                name: "Attendances");

            migrationBuilder.DropTable(
                name: "Files");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "ShiftTemplates");

            migrationBuilder.DropTable(
                name: "TenantModes");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "PermissionCategories");

            migrationBuilder.DropTable(
                name: "Scopes");

            migrationBuilder.DropTable(
                name: "Personas");

            migrationBuilder.DropTable(
                name: "Devices");

            migrationBuilder.DropTable(
                name: "EmployeeCategories");

            migrationBuilder.DropTable(
                name: "Groups");

            migrationBuilder.DropTable(
                name: "GroupTypeDefinitions");

            migrationBuilder.DropTable(
                name: "Modes");

            migrationBuilder.DropTable(
                name: "Tenants");
        }
    }
}
