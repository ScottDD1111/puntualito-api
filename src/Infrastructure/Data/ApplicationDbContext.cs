using System.Reflection;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Data;

public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<ActivationCode> ActivationCodes => Set<ActivationCode>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<PersonaRole> PersonaRoles => Set<PersonaRole>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<AttendanceValidation> AttendanceValidations => Set<AttendanceValidation>();
    public DbSet<WorkSchedule> WorkSchedules => Set<WorkSchedule>();    
    public DbSet<AttendanceState> AttendanceStates => Set<AttendanceState>();
    public DbSet<TenantBiometricSettings> TenantBiometricSettings => Set<TenantBiometricSettings>();
    public DbSet<TenantGeolocationSettings>  TenantGeolocationSettings => Set<TenantGeolocationSettings>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Mode> Modes => Set<Mode>();
    public DbSet<TenantMode> TenantModes => Set<TenantMode>();
    public DbSet<TenantModeSettings> TenantModeSettings => Set<TenantModeSettings>();
    public DbSet<GroupLocation> GroupLocations => Set<GroupLocation>();
    public DbSet<PersonAuthMethod> PersonAuthMethods => Set<PersonAuthMethod>();
    public DbSet<PersonBiometricSettings> PersonBiometricSettings => Set<PersonBiometricSettings>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Domain.Entities.File> Files => Set<Domain.Entities.File>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<GroupTypeDefinition> GroupTypeDefinitions => Set<GroupTypeDefinition>();

    public DbSet<RoleHierarchy> RoleHierarchies => Set<RoleHierarchy>();
    public DbSet<ShiftTemplate> ShiftTemplates => Set<ShiftTemplate>();
    public DbSet<ScheduleAssignment> ScheduleAssignments => Set<ScheduleAssignment>();
    public DbSet<DailyAttendanceSummary> DailyAttendanceSummaries => Set<DailyAttendanceSummary>();
    public DbSet<HourlyRate> HourlyRates => Set<HourlyRate>();
    public DbSet<EmployeeCategory> EmployeeCategories => Set<EmployeeCategory>();
    public DbSet<DeviceRawLog> DeviceRawLogs => Set<DeviceRawLog>();
    public DbSet<UnmatchedDeviceLog> UnmatchedDeviceLogs => Set<UnmatchedDeviceLog>();
    public DbSet<DirtySummary> DirtySummaries => Set<DirtySummary>();
    public DbSet<TenantApiKey> TenantApiKeys => Set<TenantApiKey>();
    public DbSet<ApiKeyUsageLog> ApiKeyUsageLogs => Set<ApiKeyUsageLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        base.OnModelCreating(builder);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseAuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedBy = "system";
                    entry.Entity.Created = DateTime.UtcNow;
                    break;

                case EntityState.Modified:
                    entry.Entity.LastModifiedBy = "system";
                    entry.Entity.LastModified = DateTime.UtcNow;
                    break;
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
