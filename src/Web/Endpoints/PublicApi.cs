using System.Text.Json;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.Endpoints;

public static class PublicApi
{
    public static IEndpointRouteBuilder MapPublicApiEndpoints(this IEndpointRouteBuilder group)
    {
        group.MapGet("/attendance-summaries", GetAttendanceSummaries).AllowAnonymous();
        group.MapGet("/persons", GetPersons).AllowAnonymous();
        group.MapGet("/labor-costs", GetLaborCosts).AllowAnonymous();
        group.MapGet("/groups", GetGroups).AllowAnonymous();
        group.MapGet("/devices", GetDevices).AllowAnonymous();
        group.MapGet("/tenant", GetTenant).AllowAnonymous();

        return group;
    }

    // ========== ATTENDANCE SUMMARIES ==========
    private static async Task<IResult> GetAttendanceSummaries(
        HttpContext ctx,
        IApplicationDbContext db,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] Guid? groupId = null,
        [FromQuery] Guid? personId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sort = null,
        [FromQuery] DateTime? updatedSince = null)
    {
        if (!HasScope(ctx, "read:attendance"))
            return ScopeError(ctx, "read:attendance");

        var tenantId = GetTenantId(ctx);
        var requestId = GetRequestId(ctx);

        // Validate required params
        if (!startDate.HasValue || !endDate.HasValue)
            return InvalidParams(ctx, "startDate and endDate are required");

        var validation = ValidateDateRange(startDate.Value, endDate.Value);
        if (validation != null)
            return ErrorResponse(ctx, 400, validation.Value.code, validation.Value.message);

        if (pageSize > 200) pageSize = 200;
        if (page < 1) page = 1;

        var query = db.DailyAttendanceSummaries
            .AsNoTracking()
            .Include(s => s.Persona)
            .Include(s => s.ResolvedShiftTemplate)
            .Where(s => s.TenantId == tenantId
                && s.WorkDate >= startDate.Value
                && s.WorkDate <= endDate.Value);

        if (groupId.HasValue)
            query = query.Where(s => s.Persona.GroupId == groupId.Value);

        if (personId.HasValue)
            query = query.Where(s => s.PersonaId == personId.Value);

        if (updatedSince.HasValue)
            query = query.Where(s => s.LastModified >= updatedSince.Value);

        // Sorting
        query = ApplySort(query, sort, new Dictionary<string, Func<IQueryable<DailyAttendanceSummary>,
            bool, IOrderedQueryable<DailyAttendanceSummary>>>
        {
            ["workDate"] = (q, asc) => asc ? q.OrderBy(s => s.WorkDate) : q.OrderByDescending(s => s.WorkDate),
            ["personName"] = (q, asc) => asc ? q.OrderBy(s => s.Persona.LastName) : q.OrderByDescending(s => s.Persona.LastName),
        }, q => q.OrderByDescending(s => s.WorkDate).ThenBy(s => s.Persona.LastName));

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                workDate = s.WorkDate.ToString("yyyy-MM-dd"),
                personId = s.PersonaId,
                personName = s.Persona.FirstName + " " + s.Persona.LastName,
                documentNumber = s.Persona.DocumentNumber,
                employeeNumber = s.Persona.EmployeeNumber,
                shiftName = s.ResolvedShiftTemplate != null ? s.ResolvedShiftTemplate.Name : (string?)null,
                checkIn = s.ActualStartTime.HasValue ? s.ActualStartTime.Value.ToString("HH:mm") : (string?)null,
                checkOut = s.ActualEndTime.HasValue ? s.ActualEndTime.Value.ToString("HH:mm") : (string?)null,
                minutesWorked = s.MinutesWorked,
                minutesOvertime = s.MinutesOvertime,
                wasLate = s.WasLate,
                minutesLate = s.MinutesLate,
                wasAbsent = s.WasAbsent,
                isCheckOutMissing = s.IsCheckOutMissing,
                overtimeApproved = s.OvertimeApproved,
                minutesOvertimeApproved = s.MinutesOvertimeApproved
            })
            .ToListAsync();

        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.TenantCode)
            .FirstOrDefaultAsync();

        AddRateLimitHeaders(ctx);
        return Results.Ok(BuildResponse(items, totalCount, page, pageSize, tenant ?? "", requestId));
    }

    // ========== PERSONS ==========
    private static async Task<IResult> GetPersons(
        HttpContext ctx,
        IApplicationDbContext db,
        [FromQuery] Guid? groupId = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sort = null,
        [FromQuery] DateTime? updatedSince = null)
    {
        if (!HasScope(ctx, "read:persons"))
            return ScopeError(ctx, "read:persons");

        var tenantId = GetTenantId(ctx);
        var requestId = GetRequestId(ctx);

        if (pageSize > 200) pageSize = 200;
        if (page < 1) page = 1;

        var query = db.Personas
            .AsNoTracking()
            .Include(p => p.Group)
            .Where(p => p.TenantId == tenantId);

        if (groupId.HasValue)
            query = query.Where(p => p.GroupId == groupId.Value);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        if (updatedSince.HasValue)
            query = query.Where(p => p.LastModified >= updatedSince.Value);

        query = ApplySort(query, sort, new Dictionary<string, Func<IQueryable<Persona>,
            bool, IOrderedQueryable<Persona>>>
        {
            ["lastName"] = (q, asc) => asc ? q.OrderBy(p => p.LastName) : q.OrderByDescending(p => p.LastName),
            ["firstName"] = (q, asc) => asc ? q.OrderBy(p => p.FirstName) : q.OrderByDescending(p => p.FirstName),
        }, q => q.OrderBy(p => p.LastName).ThenBy(p => p.FirstName));

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new
            {
                personId = p.PersonaId,
                firstName = p.FirstName,
                lastName = p.LastName,
                documentNumber = p.DocumentNumber,
                employeeNumber = p.EmployeeNumber,
                position = p.Position,
                groupId = p.GroupId,
                groupName = p.Group != null ? p.Group.Name : (string?)null,
                isActive = p.IsActive
            })
            .ToListAsync();

        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.TenantCode)
            .FirstOrDefaultAsync();

        AddRateLimitHeaders(ctx);
        return Results.Ok(BuildResponse(items, totalCount, page, pageSize, tenant ?? "", requestId));
    }

    // ========== LABOR COSTS ==========
    private static async Task<IResult> GetLaborCosts(
        HttpContext ctx,
        IApplicationDbContext db,
        IEarningsCalculationService earningsService,
        IFeatureFlagService featureFlags,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] Guid? groupId = null,
        [FromQuery] Guid? personId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        if (!HasScope(ctx, "read:earnings"))
            return ScopeError(ctx, "read:earnings");

        var tenantId = GetTenantId(ctx);
        var requestId = GetRequestId(ctx);

        // Esta ruta necesita DOS features: PublicApi (que ya chequeo el middleware) y
        // LaborCosts. Es el unico endpoint publico que expone plata, asi que el scope
        // read:earnings no alcanza por si solo: la empresa tambien tiene que tener los
        // costos laborales habilitados.
        if (!await featureFlags.IsEnabledAsync(tenantId, TenantFeature.LaborCosts))
        {
            return ErrorResponse(ctx, 403, "FEATURE_DISABLED",
                "Labor costs are not enabled for this organization");
        }

        if (!startDate.HasValue || !endDate.HasValue)
            return InvalidParams(ctx, "startDate and endDate are required");

        var validation = ValidateDateRange(startDate.Value, endDate.Value);
        if (validation != null)
            return ErrorResponse(ctx, 400, validation.Value.code, validation.Value.message);

        if (pageSize > 200) pageSize = 200;
        if (page < 1) page = 1;

        // Get persons for this tenant
        var personQuery = db.Personas
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.IsActive);

        if (groupId.HasValue)
            personQuery = personQuery.Where(p => p.GroupId == groupId.Value);

        if (personId.HasValue)
            personQuery = personQuery.Where(p => p.PersonaId == personId.Value);

        var totalCount = await personQuery.CountAsync();
        var persons = await personQuery
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new { p.PersonaId, p.FirstName, p.LastName })
            .ToListAsync();

        var results = new List<object>();
        foreach (var person in persons)
        {
            try
            {
                var earnings = await earningsService.CalculatePeriodEarningsAsync(
                    person.PersonaId, startDate.Value, endDate.Value);

                // Get attendance metrics from summaries
                var summaries = await db.DailyAttendanceSummaries
                    .AsNoTracking()
                    .Where(s => s.PersonaId == person.PersonaId
                        && s.WorkDate >= startDate.Value
                        && s.WorkDate <= endDate.Value)
                    .ToListAsync();

                var scheduledDays = summaries.Count(s => s.IsScheduledToWork);
                var daysWorked = summaries.Count(s => s.IsScheduledToWork && !s.WasAbsent && s.MinutesWorked > 0);
                var daysAbsent = summaries.Count(s => s.IsScheduledToWork && s.WasAbsent);
                var daysLate = summaries.Count(s => s.WasLate);
                var attendanceRate = scheduledDays > 0
                    ? Math.Round((double)daysWorked / scheduledDays * 100, 1)
                    : 0.0;

                results.Add(new
                {
                    personId = person.PersonaId,
                    personName = person.FirstName + " " + person.LastName,
                    scheduledDays,
                    daysWorked,
                    daysAbsent,
                    daysLate,
                    attendanceRate,
                    hoursWorked = Math.Round(earnings.TotalMinutesWorked / 60.0, 2),
                    overtimeHours = Math.Round(earnings.TotalOvertimeMinutes / 60.0, 2),
                    currency = earnings.Currency,
                    regularEarnings = earnings.TotalRegularEarnings,
                    overtimeEarnings = earnings.TotalOvertimeEarnings,
                    totalEarnings = earnings.GrandTotalEarnings
                });
            }
            catch
            {
                results.Add(new
                {
                    personId = person.PersonaId,
                    personName = person.FirstName + " " + person.LastName,
                    scheduledDays = 0,
                    daysWorked = 0,
                    daysAbsent = 0,
                    daysLate = 0,
                    attendanceRate = 0.0,
                    hoursWorked = 0.0,
                    overtimeHours = 0.0,
                    currency = string.Empty,
                    regularEarnings = 0m,
                    overtimeEarnings = 0m,
                    totalEarnings = 0m
                });
            }
        }

        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.TenantCode)
            .FirstOrDefaultAsync();

        AddRateLimitHeaders(ctx);
        return Results.Ok(BuildResponse(results, totalCount, page, pageSize, tenant ?? "", requestId));
    }

    // ========== GROUPS ==========
    private static async Task<IResult> GetGroups(
        HttpContext ctx,
        IApplicationDbContext db,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sort = null)
    {
        if (!HasScope(ctx, "read:groups"))
            return ScopeError(ctx, "read:groups");

        var tenantId = GetTenantId(ctx);
        var requestId = GetRequestId(ctx);

        if (pageSize > 200) pageSize = 200;
        if (page < 1) page = 1;

        var query = db.Groups
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId);

        query = ApplySort(query, sort, new Dictionary<string, Func<IQueryable<Group>,
            bool, IOrderedQueryable<Group>>>
        {
            ["name"] = (q, asc) => asc ? q.OrderBy(g => g.Name) : q.OrderByDescending(g => g.Name),
        }, q => q.OrderBy(g => g.Name));

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(g => new
            {
                groupId = g.GroupId,
                name = g.Name,
                memberCount = g.Members.Count,
                isActive = g.IsActive
            })
            .ToListAsync();

        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.TenantCode)
            .FirstOrDefaultAsync();

        AddRateLimitHeaders(ctx);
        return Results.Ok(BuildResponse(items, totalCount, page, pageSize, tenant ?? "", requestId));
    }

    // ========== DEVICES ==========
    private static async Task<IResult> GetDevices(
        HttpContext ctx,
        IApplicationDbContext db,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sort = null)
    {
        if (!HasScope(ctx, "read:devices"))
            return ScopeError(ctx, "read:devices");

        var tenantId = GetTenantId(ctx);
        var requestId = GetRequestId(ctx);

        if (pageSize > 200) pageSize = 200;
        if (page < 1) page = 1;

        var query = db.Devices
            .AsNoTracking()
            .Where(d => d.TenantId == tenantId
                && d.DeviceType != "MOBILE"
                && d.DeviceType != "TABLET");

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderBy(d => d.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new
            {
                deviceId = d.DeviceId,
                name = d.Name,
                serialNumber = d.PhysicalDeviceId,
                groupName = d.GroupId.HasValue
                    ? db.Groups.Where(g => g.GroupId == d.GroupId.Value).Select(g => g.Name).FirstOrDefault()
                    : (string?)null,
                isActive = d.IsActive,
                lastSyncAt = d.LastSyncAt,
                clockSkewDetected = d.ClockSkewDetected
            })
            .ToListAsync();

        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.TenantCode)
            .FirstOrDefaultAsync();

        AddRateLimitHeaders(ctx);
        return Results.Ok(BuildResponse(items, totalCount, page, pageSize, tenant ?? "", requestId));
    }

    // ========== TENANT INFO ==========
    private static async Task<IResult> GetTenant(
        HttpContext ctx,
        IApplicationDbContext db)
    {
        if (!HasScope(ctx, "read:tenant"))
            return ScopeError(ctx, "read:tenant");

        var tenantId = GetTenantId(ctx);
        var requestId = GetRequestId(ctx);

        var tenant = await db.Tenants
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => new
            {
                tenantId = t.TenantId,
                name = t.Name,
                tenantCode = t.TenantCode,
                timezone = t.Timezone,
                overtimeEnabled = t.OvertimeEnabled,
                overtimePaymentMode = t.OvertimePaymentMode.ToString()
            })
            .FirstOrDefaultAsync();

        if (tenant == null)
            return ErrorResponse(ctx, 404, "TENANT_NOT_FOUND", "Tenant not found");

        AddRateLimitHeaders(ctx);
        return Results.Ok(new
        {
            data = tenant,
            meta = new
            {
                tenant = tenant.tenantCode,
                generatedAt = DateTime.UtcNow,
                requestId = requestId
            }
        });
    }

    // ========== HELPER METHODS ==========

    private static bool HasScope(HttpContext ctx, string scope)
    {
        var scopes = ctx.Items["ApiKeyScopes"] as string ?? "[]";
        var scopeList = JsonSerializer.Deserialize<List<string>>(scopes) ?? new();
        return scopeList.Contains(scope) || scopeList.Contains("read:all");
    }

    private static Guid GetTenantId(HttpContext ctx)
    {
        return ctx.Items["ApiKeyTenantId"] is Guid id ? id : Guid.Empty;
    }

    private static string GetRequestId(HttpContext ctx)
    {
        return ctx.Items["RequestId"] as string ?? Guid.NewGuid().ToString();
    }

    private static IResult ScopeError(HttpContext ctx, string requiredScope)
    {
        var requestId = GetRequestId(ctx);
        return Results.Json(new
        {
            error = new
            {
                code = "INSUFFICIENT_SCOPE",
                message = $"This API key does not have the {requiredScope} permission",
                requestId = requestId
            }
        }, statusCode: 403);
    }

    private static IResult InvalidParams(HttpContext ctx, string message)
    {
        return ErrorResponse(ctx, 400, "INVALID_PARAMS", message);
    }

    private static IResult ErrorResponse(HttpContext ctx, int statusCode, string code, string message)
    {
        var requestId = GetRequestId(ctx);
        return Results.Json(new
        {
            error = new
            {
                code = code,
                message = message,
                requestId = requestId
            }
        }, statusCode: statusCode);
    }

    private static (string code, string message)? ValidateDateRange(DateOnly start, DateOnly end)
    {
        if (start > end)
            return ("INVALID_PARAMS", "startDate must be less than or equal to endDate");

        var days = end.DayNumber - start.DayNumber;
        if (days > 90)
            return ("DATE_RANGE_TOO_LARGE", "Date range cannot exceed 90 days");

        return null;
    }

    private static void AddRateLimitHeaders(HttpContext ctx)
    {
        ctx.Response.Headers["X-RateLimit-Limit"] = "100";
        ctx.Response.Headers["X-RateLimit-Remaining"] = "99";
        ctx.Response.Headers["X-RateLimit-Reset"] = DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeSeconds().ToString();
    }

    private static object BuildResponse(object data, int totalCount, int page, int pageSize,
        string tenantCode, string requestId)
    {
        return new
        {
            data = data,
            meta = new
            {
                totalCount = totalCount,
                page = page,
                pageSize = pageSize,
                totalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                tenant = tenantCode,
                generatedAt = DateTime.UtcNow,
                requestId = requestId
            }
        };
    }

    private static IQueryable<T> ApplySort<T>(
        IQueryable<T> query,
        string? sortParam,
        Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> sortMappings,
        Func<IQueryable<T>, IOrderedQueryable<T>> defaultSort)
    {
        if (string.IsNullOrWhiteSpace(sortParam))
            return defaultSort(query);

        var parts = sortParam.Split(':');
        var field = parts[0].Trim();
        var ascending = parts.Length < 2 || parts[1].Trim().Equals("asc", StringComparison.OrdinalIgnoreCase);

        if (sortMappings.TryGetValue(field, out var sortFunc))
            return sortFunc(query, ascending);

        return defaultSort(query);
    }
}
