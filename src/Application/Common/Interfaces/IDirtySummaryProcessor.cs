namespace CleanArchitecture.Application.Common.Interfaces;

public interface IDirtySummaryProcessor
{
    /// <summary>
    /// Recalcula los resumenes pendientes DE UNA EMPRESA.
    ///
    /// El tenant es OBLIGATORIO a proposito. Antes no habia parametro y el metodo procesaba y
    /// BORRABA la cola de todas las empresas: lo llaman los dos webhooks anonimos de los relojes,
    /// asi que un fichaje en la empresa A disparaba el recalculo de la B y le vaciaba la cola.
    /// Si el recalculo de A fallaba a la mitad, los pendientes de B quedaban borrados sin
    /// recalcular y sus resumenes no se actualizaban nunca.
    ///
    /// Si algun dia hace falta un job global, que recorra los tenants: que el llamador elija es
    /// justamente lo que faltaba.
    /// </summary>
    Task ProcessDirtySummariesAsync(Guid tenantId, CancellationToken ct = default);
}
