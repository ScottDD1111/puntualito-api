using CleanArchitecture.Application.AuditLogs.Dtos;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.AuditLogs.Queries.GetAuditLogs;



public record GetAuditLogsQuery : IRequest<PaginatedAuditLogsDto>
{
    public Guid? TenantId { get; init; }
    public string? Action { get; init; }
    public LogLevel? LogLevel { get; init; } // Filtrar por enum
    public EventType? EventType { get; init; } // Filtrar por enum
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public bool? Success { get; init; }
    public Guid? UserId { get; init; }
    public Guid? PersonId { get; init; }
    public string? SearchTerm { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? SortBy { get; init; } = "Timestamp";
    public string? SortDirection { get; init; } = "DESC";
}

public class GetAuditLogsQueryHandler : IRequestHandler<GetAuditLogsQuery, PaginatedAuditLogsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _permissionService;

    public GetAuditLogsQueryHandler(
        IApplicationDbContext context,
        IUser currentUser,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<PaginatedAuditLogsDto> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken)
    {
        // 1. VALIDAR QUE SEA SUPER_ADMIN
        if (string.IsNullOrEmpty(_currentUser.PersonaId) || !Guid.TryParse(_currentUser.PersonaId, out var currentUserGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        if (!await _permissionService.HasRoleAsync(currentUserGuid, "SUPER_ADMIN"))
        {
            throw new UnauthorizedAccessException("Solo los SUPER_ADMIN pueden acceder a los logs de auditoría");
        }

        // 2. CONSTRUIR QUERY BASE
        var query = _context.AuditLogs.AsQueryable();

        // 3. APLICAR FILTROS
        if (request.TenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == request.TenantId.Value);
        }

        if (!string.IsNullOrEmpty(request.Action))
        {
            query = query.Where(a => a.Action == request.Action);
        }

        if (request.LogLevel.HasValue)
        {
            query = query.Where(a => a.LogLevel == request.LogLevel.Value);
        }

        if (request.EventType.HasValue)
        {
            query = query.Where(a => a.EventType == request.EventType.Value);
        }

        if (request.FromDate.HasValue)
        {
            query = query.Where(a => a.Timestamp >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            var toDateEnd = request.ToDate.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(a => a.Timestamp <= toDateEnd);
        }

        if (request.Success.HasValue)
        {
            query = query.Where(a => a.Success == request.Success.Value);
        }

        if (request.PersonId.HasValue)
        {
            query = query.Where(a => a.PersonaId == request.PersonId.Value);
        }

        if (request.PersonId.HasValue)
        {
            query = query.Where(a => a.PersonaId == request.PersonId.Value);
        }

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(a =>
                a.IpAddress.ToLower().Contains(searchTerm) ||
                (a.UserAgent != null && a.UserAgent.ToLower().Contains(searchTerm)) ||
                a.EntityType.ToLower().Contains(searchTerm) ||
                (a.AdditionalData != null && a.AdditionalData.ToLower().Contains(searchTerm))
            );
        }

        // 4. OBTENER TOTAL ANTES DE PAGINAR
        var totalCount = await query.CountAsync(cancellationToken);

        // 5. ORDENAMIENTO
        query = request.SortBy?.ToLower() switch
        {
            "action" => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.Action)
                : query.OrderByDescending(a => a.Action),
            "loglevel" => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.LogLevel)
                : query.OrderByDescending(a => a.LogLevel),
            "eventtype" => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.EventType)
                : query.OrderByDescending(a => a.EventType),
            "success" => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.Success)
                : query.OrderByDescending(a => a.Success),
            "duration" => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.DurationMs)
                : query.OrderByDescending(a => a.DurationMs),
            "tenant" => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.TenantId)
                : query.OrderByDescending(a => a.TenantId),
            _ => request.SortDirection == "ASC"
                ? query.OrderBy(a => a.Timestamp)
                : query.OrderByDescending(a => a.Timestamp)
        };

        // 6. PAGINACIÓN
        var logs = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        // 7. OBTENER DATOS RELACIONADOS
        var tenantIds = logs.Select(l => l.TenantId).Distinct().ToList();
        
        var userIds = logs.Where(l => l.PersonaId.HasValue)
                         .Select(l => l.PersonaId!.Value)
                         .Distinct()
                         .ToList();

        var personIds = logs.Where(l => l.PersonaId.HasValue)
                           .Select(l => l.PersonaId!.Value)
                           .Distinct()
                           .ToList();

        var tenants = await _context.Tenants
            .Where(t => tenantIds.Contains(t.TenantId))
            .ToDictionaryAsync(t => t.TenantId, t => t.Name, cancellationToken);

        var users = new Dictionary<Guid, (string Email, string FullName)>();
        if (userIds.Any())
        {
            users = await _context.Personas
                .Where(u => userIds.Contains(u.PersonaId))
                .ToDictionaryAsync(
                    u => u.PersonaId,
                    u => (u.Email ?? string.Empty, $"{u.FirstName} {u.LastName}".Trim()),
                    cancellationToken);
        }

        var persons = new Dictionary<Guid, string>();
        if (personIds.Any())
        {
            persons = await _context.Personas
                .Where(p => personIds.Contains(p.PersonaId))
                .ToDictionaryAsync(
                    p => p.PersonaId,
                    p => $"{p.FirstName} {p.LastName}".Trim(),
                    cancellationToken);
        }

        // 8. MAPEAR A DTOs
        var items = logs.Select(log => new AuditLogDto
        {
            LogId = log.LogId,
            TenantId = log.TenantId,
            TenantName = tenants.GetValueOrDefault(log.TenantId),
            
            UserId = log.PersonaId,
            UserEmail = log.PersonaId.HasValue && users.ContainsKey(log.PersonaId.Value)
                ? users[log.PersonaId.Value].Email
                : null,
            UserFullName = log.PersonaId.HasValue && users.ContainsKey(log.PersonaId.Value)
                ? users[log.PersonaId.Value].FullName
                : null,
            
            PersonId = log.PersonaId,
            PersonFullName = log.PersonaId.HasValue && persons.ContainsKey(log.PersonaId.Value)
                ? persons[log.PersonaId.Value]
                : null,
            
            LogLevel = log.LogLevel.ToString(),
            EventType = log.EventType.ToString(),
            Success = log.Success,
            DurationMs = log.DurationMs,
            
            Action = log.Action,
            EntityType = log.EntityType,
            EntityId = log.EntityId,
            
            ErrorMessage = ExtractErrorMessage(log),
            IpAddress = log.IpAddress,
            Timestamp = log.Timestamp
        }).ToList();

        return new PaginatedAuditLogsDto
        {
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    private static string? ExtractErrorMessage(AuditLog log)
    {
        if (log.Success || string.IsNullOrEmpty(log.AdditionalData))
            return null;

        try
        {
            // Intentar parsear JSON para extraer mensaje de error
            var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(log.AdditionalData);
            if (data != null && data.ContainsKey("ErrorMessage"))
                return data["ErrorMessage"]?.ToString();
        }
        catch
        {
            // Si falla el parseo, retornar los primeros 100 caracteres
            return log.AdditionalData.Length > 100 
                ? log.AdditionalData.Substring(0, 100) + "..." 
                : log.AdditionalData;
        }

        return null;
    }
}
