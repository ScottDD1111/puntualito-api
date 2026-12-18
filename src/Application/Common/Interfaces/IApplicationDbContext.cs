using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using DomainFile = CleanArchitecture.Domain.Entities.File;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<Role> Roles { get; }
    DbSet<Persona> Personas { get; }
    DbSet<PersonaRole> PersonaRoles { get; }
    DbSet<Attendance> Attendances { get; }
    DbSet<Group> Groups { get; }
    DbSet<TenantGeolocationSettings> TenantGeolocationSettings { get; }
    DbSet<TenantBiometricSettings> TenantBiometricSettings { get; }
    DbSet<AttendanceState> AttendanceStates { get; }
    DbSet<AttendanceValidation> AttendanceValidations { get; }
    DbSet<WorkSchedule> WorkSchedules { get; }
    DbSet<Device> Devices { get; }
    DbSet<Mode> Modes { get; }
    DbSet<TenantMode> TenantModes { get; }
    DbSet<TenantModeSettings> TenantModeSettings { get; }
    DbSet<GroupLocation> GroupLocations { get; }
    DbSet<PersonAuthMethod> PersonAuthMethods { get; }
    DbSet<PersonBiometricSettings> PersonBiometricSettings { get; }
    DbSet<LeaveRequest> LeaveRequests { get; }
    DbSet<DomainFile> Files { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<RoleHierarchy> RoleHierarchies { get; }
    DbSet<GroupTypeDefinition> GroupTypeDefinitions { get; }
    DbSet<ShiftTemplate> ShiftTemplates { get; }
    DbSet<ScheduleAssignment> ScheduleAssignments { get; }
    DbSet<DailyAttendanceSummary> DailyAttendanceSummaries { get; }
    DbSet<HourlyRate> HourlyRates { get; }
    DbSet<EmployeeCategory> EmployeeCategories { get; }
    DbSet<DeviceRawLog> DeviceRawLogs { get; }
    DbSet<UnmatchedDeviceLog> UnmatchedDeviceLogs { get; }
    DbSet<DirtySummary> DirtySummaries { get; }
    DbSet<TenantApiKey> TenantApiKeys { get; }
    DbSet<ApiKeyUsageLog> ApiKeyUsageLogs { get; }
    DbSet<ActivationCode> ActivationCodes { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
