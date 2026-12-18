using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Domain.Entities;
using FluentAssertions;
using NUnit.Framework;
using System.Text.Json;

namespace CleanArchitecture.Application.UnitTests.Tenants;

/// <summary>
/// Protege el contrato CONGELADO de feature flags: docs/07-contrato-feature-flags.md.
///
/// Por que existe este fixture: durante el mapeo, tres analisis independientes propusieron
/// tres formatos incompatibles para esta misma cosa. Si se hubiera implementado asi, el
/// frontend habria leido undefined y caido a su default PARA SIEMPRE, sin ningun error
/// visible, hasta que un cliente reclamara que una feature que pago no aparece.
///
/// Un rename de propiedad en C# no rompe nada que el compilador pueda ver: rompe a dos
/// clientes en silencio. Estos tests son la unica guarda contra eso.
/// </summary>
[TestFixture]
public class TenantFeaturesDtoContractTests
{
    /// <summary>Las mismas opciones que usa la API para serializar (camelCase).</summary>
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Las 7 claves del contrato, literales. NO derivar de nameof().</summary>
    private static readonly string[] ClavesDelContrato =
    {
        "laborCosts",
        "facialRecognition",
        "supervisorMode",
        "biometricDevices",
        "overtimeApprovalWorkflow",
        "directorRole",
        "publicApi"
    };

    private static Tenant TenantConSolo(string columna)
    {
        var t = new Tenant
        {
            TenantCode = "TEST",
            Name = "Test",
            LaborCostsEnabled = false,
            FacialRecognitionEnabled = false,
            SupervisorModeEnabled = false,
            BiometricDevicesEnabled = false,
            OvertimeApprovalWorkflowEnabled = false,
            DirectorRoleEnabled = false,
            PublicApiEnabled = false
        };

        switch (columna)
        {
            case nameof(Tenant.LaborCostsEnabled): t.LaborCostsEnabled = true; break;
            case nameof(Tenant.FacialRecognitionEnabled): t.FacialRecognitionEnabled = true; break;
            case nameof(Tenant.SupervisorModeEnabled): t.SupervisorModeEnabled = true; break;
            case nameof(Tenant.BiometricDevicesEnabled): t.BiometricDevicesEnabled = true; break;
            case nameof(Tenant.OvertimeApprovalWorkflowEnabled): t.OvertimeApprovalWorkflowEnabled = true; break;
            case nameof(Tenant.DirectorRoleEnabled): t.DirectorRoleEnabled = true; break;
            case nameof(Tenant.PublicApiEnabled): t.PublicApiEnabled = true; break;
            default: throw new ArgumentException($"columna desconocida: {columna}");
        }

        return t;
    }

    [Test]
    public void ElJsonTieneExactamenteLas7ClavesDelContrato()
    {
        var json = JsonSerializer.Serialize(new TenantFeaturesDto(), WebOptions);
        using var doc = JsonDocument.Parse(json);

        var claves = doc.RootElement.EnumerateObject().Select(p => p.Name).ToList();

        claves.Should().BeEquivalentTo(ClavesDelContrato,
            "las claves JSON son el contrato con el frontend y el movil: un rename las " +
            "rompe en silencio, sin error visible");
    }

    [TestCase(nameof(Tenant.LaborCostsEnabled), "laborCosts")]
    [TestCase(nameof(Tenant.FacialRecognitionEnabled), "facialRecognition")]
    [TestCase(nameof(Tenant.SupervisorModeEnabled), "supervisorMode")]
    [TestCase(nameof(Tenant.BiometricDevicesEnabled), "biometricDevices")]
    [TestCase(nameof(Tenant.OvertimeApprovalWorkflowEnabled), "overtimeApprovalWorkflow")]
    [TestCase(nameof(Tenant.DirectorRoleEnabled), "directorRole")]
    [TestCase(nameof(Tenant.PublicApiEnabled), "publicApi")]
    public void CadaColumnaLlegaASuPropiaClave(string columna, string claveEsperada)
    {
        // Se prende UNA sola columna y se verifica que se encienda UNA sola clave, la que
        // corresponde. Si el mapeo cruza dos cables, este test lo agarra.
        var json = JsonSerializer.Serialize(TenantFeaturesDto.From(TenantConSolo(columna)), WebOptions);
        using var doc = JsonDocument.Parse(json);

        foreach (var clave in ClavesDelContrato)
        {
            var valor = doc.RootElement.GetProperty(clave).GetBoolean();
            valor.Should().Be(clave == claveEsperada,
                $"con solo {columna} prendida, la unica clave en true debe ser {claveEsperada}");
        }
    }

    [Test]
    public void LosDefaultsDeV1_SoloPrendenLaborCosts()
    {
        var dto = TenantFeaturesDto.V1Defaults();

        dto.LaborCosts.Should().BeTrue();
        dto.FacialRecognition.Should().BeFalse();
        dto.SupervisorMode.Should().BeFalse();
        dto.BiometricDevices.Should().BeFalse();
        dto.OvertimeApprovalWorkflow.Should().BeFalse();
        dto.DirectorRole.Should().BeFalse();
        dto.PublicApi.Should().BeFalse();
    }
}
