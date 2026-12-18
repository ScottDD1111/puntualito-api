using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Commands.UpdateModeSettings;

public record UpdateModeSpecificSettingsCommand : IRequest<UpdateTenantModeSpecificSettingsResult>
{
    public Guid TenantId { get; init; }
    public string ModeKey { get; init; } = string.Empty;
    public int? MaxGroupSize { get; init; }
    public decimal? AutoConfirmThreshold { get; init; }
    public bool OfflineCapabilityEnabled { get; init; } = true;
    public int SyncFrequencyMinutes { get; init; } = 15;
    public int EvidenceRetentionDays { get; init; } = 30;
    public string? CustomConfiguration { get; init; }
}
