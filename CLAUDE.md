# Puntualito — Backend

> Contexto general del proyecto, boundaries compartidos y ruteo multi-repo:
> `CLAUDE.md` de la carpeta padre. Este archivo cubre solo lo específico del backend.

## Stack

.NET 8 · Clean Architecture · CQRS con MediatR · EF Core · Azure SQL Server

```
src/
├── Domain/          ← entidades y enums. No depende de nada
├── Application/     ← Commands, Queries, handlers, DTOs, interfaces
├── Infrastructure/  ← DbContext, migraciones, servicios, middleware
└── Web/             ← endpoints HTTP, Program.cs, pipeline de middleware
```

Guía detallada: `docs/ARQUITECTURA_Y_GUIA_DE_DESARROLLO.md`

## Convenciones

- **CQRS estricto:** Commands modifican, Queries leen. Cada uno con su handler.
- Los endpoints heredan de `EndpointGroupBase` y se registran solos por reflexión
  (`WebApplicationExtensions.MapEndpoints`).
- Si agregás una entidad: `DbSet` en `IApplicationDbContext` **y** en `ApplicationDbContext`.
- Configuración de entidades con Fluent API en `Infrastructure/Data/Configurations/`.
- Nombres de clases y propiedades en inglés; mensajes de usuario en español.

## Comandos

```bash
dotnet build
dotnet test
dotnet build src/Infrastructure/Infrastructure.csproj --no-restore   # build rápido
```

**Tests:** NUnit + Moq + FluentAssertions. Concentrados en el cálculo de summaries,
snapshots, validadores de turnos y geo. **La Fase 3 del pipeline aplica completa acá:**
escribí tests y corré la suite entera.

El CI corre `Application.UnitTests`, `Domain.UnitTests` y `Web.UnitTests` antes de
publicar, así que un test roto **no llega a producción** (task 003).
`Application.FunctionalTests` usa Testcontainers y queda afuera del CI;
`Infrastructure.IntegrationTests` todavía no tiene ningún test.

Para mockear un `IApplicationDbContext`, el patrón del proyecto es el helper
`CreateMockDbSet<T>` que hay en cada fixture, con `TestAsyncQueryProvider`. **No soporta
`.Include()`**: si el código bajo test usa `Include`, extraé la lógica a un método puro
y testeá eso, en vez de pelear con el mock.

## Reglas específicas

### Timestamps — SIEMPRE UTC
Todo timestamp en la DB está en UTC. El móvil manda UTC, el backend guarda UTC.
La conversión a hora local del tenant (`Tenants.Timezone`, formato IANA) se hace solo
dentro del cálculo, para comparar contra el turno. Nunca guardes hora local.

### Armar una base de datos desde cero

Una sola migración, generada desde el modelo. Base vacía, esquema completo:

```bash
dotnet build -p:SkipNSwag=True
dotnet ef database update --project src/Infrastructure --startup-project src/Web --no-build
```

O directamente arrancando la app, que llama a `MigrateAsync` y aplica lo que falte:

```bash
cd src/Web && ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5050 \
  dotnet bin/Debug/net8.0/CleanArchitecture.Web.dll --no-launch-profile
```

Dos detalles que cuestan una hora si no se saben:
- **Compilá antes con `-p:SkipNSwag=True`, y recién ahí `--no-build`.** `dotnet ef` compila
  el proyecto Web y NSwag corre post-build y falla. Pero con el DLL desactualizado EF no ve
  las migraciones nuevas, no aplica nada y **igual imprime `Done.`**: deja la base vacía con
  su tabla de historial y parece que salió bien.
- Usar **`--no-launch-profile`** o `ASPNETCORE_URLS`: el perfil de
  `launchSettings.json` pide HTTPS y falla sin certificado de desarrollo.

**Esto antes no se podía hacer.** `InitialCreate` estaba fechada nueve días DESPUÉS de
migraciones que alteraban tablas que ella misma creaba, y EF aplica por timestamp:
intentaba el `ALTER` antes del `CREATE` y moría con error 4902. Encima 6 de las 15
migraciones no tenían `.Designer.cs`, así que EF ni sabía que existían. Nada de eso daba
señal, porque `MigrateAsync` se llama dentro de un `try/catch` que se traga la excepción
y deja la base a medio armar.

Las 18 migraciones viejas se consolidaron en una sola generada desde el modelo. Siguen en el
historial de git si hace falta leerlas.

Hubo un `SchemaBootstrapGenerator.cs` y un flag `--generate-schema` que armaban el esquema
por fuera de las migraciones, falseando `__EFMigrationsHistory` para que `MigrateAsync` no
reaplicara nada. **Se sacaron**: eran dos mecanismos escribiendo la misma tabla con criterios
distintos, que es cómo se llega a que un camino paralelo se desincronice sin que nadie se
entere. Si hace falta leerlos, están en git hasta el commit que los borra.

### SQL manual: `QUOTED_IDENTIFIER` tiene que estar en ON

Las tablas de este esquema tienen **índices filtrados**, y SQL Server exige
`QUOTED_IDENTIFIER ON` para cualquier `INSERT` o `UPDATE` sobre ellas. Cada invocación de
`sqlcmd` arranca con esa opción en **OFF**.

Resultado: un `sqlcmd -Q "INSERT ..."` falla con `Msg 1934`. Y si la salida se redirige a
`/dev/null`, **falla en silencio**.

```bash
# MAL — falla con Msg 1934
sqlcmd -Q "INSERT INTO Devices (...) VALUES (...)"

# BIEN
sqlcmd -Q "SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; INSERT INTO Devices (...) VALUES (...)"
```

Costó tres falsos negativos en el script de verificación: el `INSERT` de un dispositivo
falló callado y las dos pruebas que dependían de ese dispositivo dieron resultados que
parecían bugs del producto.

### Migraciones — se generan con `dotnet ef`, se aplican a mano en Azure

```bash
dotnet build -p:SkipNSwag=True
dotnet ef migrations add <Nombre> \
  --project src/Infrastructure --startup-project src/Web --no-build
```

**No escribas el archivo a mano.** El atributo `[Migration]` vive en el `.Designer.cs`, y el
modelo se refleja en `ApplicationDbContextModelSnapshot.cs`. Una migración escrita a mano no
trae ninguno de los dos: EF no la descubre, no la aplica, no la lista y no avisa. Así se
llegó a tener seis migraciones invisibles, y por eso este `CLAUDE.md` ya no documenta ese
camino.

En producción no se corre `database update`: se saca el SQL con
`dotnet ef migrations script <desde> <hasta>`, se aplica a mano y se registra la fila en
`__EFMigrationsHistory`.

`tests/Application.UnitTests/Migrations/CadenaDeMigracionesTests.cs` corre en el CI y
falla si el modelo quedó sin migrar, si a una migración le falta el `.Designer.cs`, o si
la migración que crea las tablas deja de ser la primera de la cadena.

Crear una migración es **ASK FIRST**.

### El summary se recalcula en cada marca
`MarkAttendanceCommandHandler` llama a `UpdateDailySummaryAsync` sincrónicamente.
El flujo normal no depende de ningún job. El único hueco son las ausencias
(persona programada que no marcó), que necesitan job nocturno.

### Snapshots de integridad histórica
`DailyAttendanceSummary` guarda copia de la config del turno al momento del cálculo.
Si tocás el cálculo, **no rompas esto**: cambiar un turno no debe alterar registros pasados.

## Archivos críticos

| Archivo | Cuándo tocarlo |
|---|---|
| `Infrastructure/Services/Schedule/DailyAttendanceService.cs` | Cálculo de puntualidad, overtime, horas |
| `Infrastructure/Services/Schedule/ScheduleResolutionService.cs` | Resolución de turno (persona > grupo) |
| `Domain/Helpers/ShiftTimeHelper.cs` | Turnos que cruzan medianoche |
| `Application/Groups/Commands/BulkCreatePersons/` | Importación de Excel |
| `Web/Program.cs` | Pipeline de middleware y su orden |

## Gotchas conocidos

- **Line endings mixtos.** El repo no tiene `.gitattributes` y hay archivos en CRLF y
  otros en LF. Si editás un archivo con un script, **preservá los line endings originales**:
  escribir un archivo CRLF como LF produce un diff donde cada línea aparece como borrada y
  agregada con texto idéntico (1084 líneas de diff para un cambio de 42), que oculta el
  cambio real y es imposible de revisar. Verificá con `git diff --stat` antes de commitear.

- NSwag corre post-build y puede fallar por DB local. No es crítico.
- Paquetes NuGet con vulnerabilidad rompen el CI (NU1902/NU1903): se agregan al `NoWarn`
  de `Directory.Build.props`.
- `AllowAnonymous` en varios endpoints que SÍ validan JWT dentro del handler. No es un
  agujero, pero la autorización está en la capa equivocada (gap I6).
