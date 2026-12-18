using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Planillas;
using ClosedXML.Excel;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Queries.GetImportTemplate;

/// <summary>
/// Genera el .xlsx modelo que descarga el cliente.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 1.
///
/// Existe porque si el cliente arma la planilla de cero, los encabezados nunca coinciden y
/// la primera importacion falla. El modelo es lo que hace que el flujo funcione a la
/// primera, que es toda la promesa.
/// </summary>
public record GetImportTemplateQuery : IRequest<byte[]>;

public class GetImportTemplateQueryHandler : IRequestHandler<GetImportTemplateQuery, byte[]>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetImportTemplateQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<byte[]> Handle(GetImportTemplateQuery request, CancellationToken cancellationToken)
    {
        var tenantId = _currentUser.TenantId;

        // La columna de tarifa solo aparece si la empresa contrato costos laborales. Ofrecerle
        // una columna de plata a quien no tiene la feature es prometerle algo que despues no
        // va a ver en ningun reporte.
        var tieneCostosLaborales = tenantId is not null
            && await _context.Tenants
                .Where(t => t.TenantId == tenantId)
                .Select(t => t.LaborCostsEnabled)
                .FirstOrDefaultAsync(cancellationToken);

        // Los turnos que la empresa TIENE, no una lista fija. El cliente completa esta
        // columna mirando el ejemplo y el comentario del encabezado, asi que ofrecerle un
        // codigo que no existe en su empresa es mandarlo a una importacion fallida.
        var turnos = tenantId is null
            ? new List<string>()
            : await _context.ShiftTemplates
                .AsNoTracking()
                .Where(t => t.TenantId == tenantId && t.IsActive)
                .OrderBy(t => t.StartTime)
                .Select(t => t.Code)
                .ToListAsync(cancellationToken);

        var columnas = new List<(string Nombre, bool Obligatoria, string Ejemplo)>
        {
            (PlanillaDePersonas.ColumnaDocumento, true,  "30123456"),
            (PlanillaDePersonas.ColumnaNombre,    true,  "Pedro"),
            (PlanillaDePersonas.ColumnaApellido,  true,  "Gomez"),
            (PlanillaDePersonas.ColumnaGrupo,     true,  "Deposito"),
            (PlanillaDePersonas.ColumnaTurno,     true,  turnos.FirstOrDefault() ?? "MANANA"),
            (PlanillaDePersonas.ColumnaEmail,     false, "pedro@empresa.com"),
            (PlanillaDePersonas.ColumnaPuesto,    false, "Operario"),
        };

        if (tieneCostosLaborales)
        {
            columnas.Add((PlanillaDePersonas.ColumnaTarifa, false, "1500,50"));
        }

        using var workbook = new XLWorkbook();
        var hoja = workbook.Worksheets.Add("Personas");

        for (var i = 0; i < columnas.Count; i++)
        {
            var (nombre, obligatoria, ejemplo) = columnas[i];
            var col = i + 1;

            var encabezado = hoja.Cell(1, col);
            encabezado.Value = nombre;
            encabezado.Style.Font.Bold = true;
            encabezado.Style.Fill.BackgroundColor = obligatoria ? XLColor.LightBlue : XLColor.WhiteSmoke;

            // Las obligatorias se distinguen de un vistazo: el cliente no va a leer un
            // instructivo antes de llenar la planilla.
            var ayuda = nombre == PlanillaDePersonas.ColumnaTurno && turnos.Count > 0
                ? $"Obligatoria. Turnos de tu empresa: {string.Join(", ", turnos)}"
                : obligatoria
                    ? "Obligatoria"
                    : "Opcional: se puede dejar vacia";

            encabezado.GetComment().AddText(ayuda);

            hoja.Cell(2, col).Value = ejemplo;
            hoja.Cell(2, col).Style.Font.Italic = true;
            hoja.Cell(2, col).Style.Font.FontColor = XLColor.Gray;

            hoja.Column(col).Width = Math.Max(14, nombre.Length + 4);
        }

        // NO se agrega una fila de instrucciones debajo del ejemplo. Se probo y el parser la
        // lee como una fila de datos incompleta: el cliente baja el modelo, lo sube tal cual,
        // y le aparece un problema que generamos nosotros. La explicacion va en los
        // comentarios de los encabezados, que no son datos.
        hoja.SheetView.FreezeRows(1);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}
