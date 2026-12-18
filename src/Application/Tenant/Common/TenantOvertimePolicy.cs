using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Tenants.Common;

/// <summary>
/// El arbol de decision de la seccion 5 del contrato, en UN solo lugar.
///
/// Contrato: docs/07-contrato-feature-flags.md (carpeta padre), seccion 5.
///
/// Por que vive aca y no dentro de un handler: hay dos caminos que escriben el flag
/// OvertimeApprovalWorkflow — el alta de la empresa y el update de features — y el
/// contrato exige que el flag y la politica se escriban coherentes en la MISMA
/// transaccion en los dos. Si cada handler tuviera su propia copia del arbol, el mismo
/// set de flags produciria politicas distintas segun si se eligio al crear o despues, y
/// la que quedaria desactualizada es la que toca plata.
/// </summary>
public static class TenantOvertimePolicy
{
    /// <summary>
    /// Alinea la politica de horas extra con el flag de workflow de aprobacion.
    ///
    /// Los efectos se acumulan en <paramref name="sideEffects"/> porque el usuario tiene
    /// que ver que el cambio toco mas cosas que el booleano que movio.
    /// </summary>
    public static void Apply(
        Domain.Entities.Tenant tenant,
        bool workflowEnabled,
        List<string> sideEffects)
    {
        if (workflowEnabled)
        {
            // Al PRENDER el workflow, la politica pasa a requerir aprobacion: para eso se
            // prende. Pero si el cliente eligio TrackOnly (no pagar extras), eso se
            // respeta: son dos decisiones distintas.
            if (tenant.OvertimePaymentMode == OvertimePaymentMode.TrackOnly)
            {
                sideEffects.Add("La politica quedo en TrackOnly: el cliente eligio no pagar extras.");
                return;
            }

            tenant.OvertimeRequiresApproval = true;
            tenant.OvertimePaymentMode = OvertimePaymentMode.RequiresApproval;
            sideEffects.Add("Las horas extra ahora requieren aprobacion manual.");
            return;
        }

        // Al APAGAR el workflow:
        if (tenant.OvertimePaymentMode == OvertimePaymentMode.TrackOnly)
        {
            // "No pago extras" y "no tengo pantallas de aprobacion" son decisiones
            // distintas. No se convierte un TrackOnly deliberado en pago automatico.
            sideEffects.Add("La politica quedo en TrackOnly: el cliente eligio no pagar extras.");
            return;
        }

        tenant.OvertimeRequiresApproval = false;
        tenant.OvertimePaymentMode = OvertimePaymentMode.Automatic;
        sideEffects.Add("Las horas extra ahora se pagan automaticamente.");

        // OvertimeEnabled y OvertimeMinimumMinutes NO se tocan nunca: son politica del
        // cliente, no consecuencia de este flag.
    }
}
