namespace CleanArchitecture.Application.Attendances.Dtos.Stats;

    public class AttendanceStatsDto
    {
        public DateTime Date { get; set; }
        public Guid? GroupId { get; set; }
        public DayStatsDto Today { get; set; } = new();
        public MonthStatsDto ThisMonth { get; set; } = new();
    }

    public class DayStatsDto
    {
        public int TotalRecords { get; set; }
        public int TotalEntries { get; set; }
        public int TotalExits { get; set; }
        public int UniquePersonsCount { get; set; }
    }

    public class MonthStatsDto
    {
        public int TotalRecords { get; set; }
        public int TotalEntries { get; set; }
        public int TotalExits { get; set; }
        public int UniquePersonsCount { get; set; }
        public int AverageRecordsPerDay { get; set; }
    }

// Clases helper
    public class AttendanceSecurityContext
    {
        public Guid PersonaId { get; set; }
        public Guid? TenantId { get; set; }
        public IEnumerable<string> PersonaRoles { get; set; } = [];
        public bool CanViewAllTenantAttendances { get; set; }
        public bool CanViewGroupAttendances { get; set; }
        public bool IsGlobalUser { get; set; }
    }

