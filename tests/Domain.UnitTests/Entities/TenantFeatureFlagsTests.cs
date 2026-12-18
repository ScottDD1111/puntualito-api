using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>
/// Los defaults de los feature flags no son un detalle cosmetico: definen que ve una
/// empresa recien creada. Si alguno se invierte por accidente, un cliente nuevo arranca
/// con una feature que no pago, o sin una que si.
///
/// Contrato: docs/07-contrato-feature-flags.md seccion 1 (carpeta padre).
/// </summary>
[TestFixture]
public class TenantFeatureFlagsTests
{
    private static Tenant NuevoTenant() => new()
    {
        TenantCode = "TEST",
        Name = "Empresa de prueba"
    };

    [Test]
    public void LaborCosts_EsElUnicoFlagPrendidoPorDefault()
    {
        var tenant = NuevoTenant();

        tenant.LaborCostsEnabled.Should().BeTrue(
            "los costos laborales son la unica feature prendida en v1");
    }

    [Test]
    public void LasOtrasSeisFeaturesNacenApagadas()
    {
        var tenant = NuevoTenant();

        tenant.FacialRecognitionEnabled.Should().BeFalse();
        tenant.SupervisorModeEnabled.Should().BeFalse();
        tenant.BiometricDevicesEnabled.Should().BeFalse();
        tenant.OvertimeApprovalWorkflowEnabled.Should().BeFalse();
        tenant.DirectorRoleEnabled.Should().BeFalse();
        tenant.PublicApiEnabled.Should().BeFalse();
    }

    [Test]
    public void LaPoliticaDeOvertime_NaceEnPagoAutomatico()
    {
        // Este test cubre un bug que ya existia: CreateTenantCommandHandler no setea
        // ningun campo de overtime, asi que toda empresa nueva heredaba estos defaults.
        // Con RequiresApproval y nadie aprobando, las horas extra nunca entraban al costo
        // y el reporte de sueldos salia corto.
        //
        // v1 paga las extras automaticamente, coherente con que el flag de aprobacion
        // nazca apagado. Si alguien revierte estos defaults, este test lo frena.
        var tenant = NuevoTenant();

        tenant.OvertimeRequiresApproval.Should().BeFalse(
            "sin aprobacion manual, las extras tienen que pagarse solas");
        tenant.OvertimePaymentMode.Should().Be(OvertimePaymentMode.Automatic);
        tenant.OvertimeApprovalWorkflowEnabled.Should().BeFalse(
            "el flag y la politica tienen que ser coherentes entre si");
    }

    [Test]
    public void LosFlagsSonIndependientes_NoHayNivelesDePlan()
    {
        // No existe PlanTier: cada interruptor se prende por separado, porque el precio y
        // los planes quedaron deliberadamente sin definir. Este test documenta esa decision
        // y rompe si alguien agrega un nivel de plan que resuelva el set.
        var tenant = NuevoTenant();

        tenant.FacialRecognitionEnabled = true;

        tenant.FacialRecognitionEnabled.Should().BeTrue();
        tenant.SupervisorModeEnabled.Should().BeFalse(
            "prender una feature no debe arrastrar otras");
        tenant.LaborCostsEnabled.Should().BeTrue();
    }
}
