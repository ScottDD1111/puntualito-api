using System.Linq.Expressions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Devices.Commands;
using CleanArchitecture.Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Devices;

/// <summary>
/// El numero de serie de un dispositivo es unico en TODA la base, no por empresa:
/// AK_Devices_PhysicalDeviceId es una clave alternativa sin filtro de tenant.
///
/// La validacion filtraba por empresa, asi que un serie ya usado en otra no aparecia, el chequeo
/// pasaba de largo y el SaveChanges reventaba con
/// "Violation of UNIQUE KEY constraint 'AK_Devices_PhysicalDeviceId'": el admin recibia un 500
/// en vez del mensaje que ese mismo bloque le queria dar.
///
/// Esto SI se puede testear con mocks, al reves que las violaciones de indice contra la base:
/// lo que se verifica no es la restriccion de SQL Server, es que la consulta previa mire donde
/// tiene que mirar.
/// </summary>
[TestFixture]
public class CreateDeviceUnicidadTests
{
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MiEmpresa = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtraEmpresa = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private const string SerieRepetida = "SERIE-QUE-YA-EXISTE";

    private Mock<IApplicationDbContext> _context = null!;
    private Mock<IUser> _usuario = null!;
    private Mock<IAppLogger> _logger = null!;
    private Mock<IRolePermissionService> _permisos = null!;
    private List<Device> _dispositivos = null!;

    [SetUp]
    public void SetUp()
    {
        var admin = new Persona
        {
            PersonaId = AdminId,
            TenantId = MiEmpresa,
            FirstName = "Ana",
            LastName = "Admin",
        };

        _dispositivos = new List<Device>();

        _context = new Mock<IApplicationDbContext>();
        _context.Setup(x => x.Personas).Returns(CreateMockDbSet(new List<Persona> { admin }).Object);
        _context.Setup(x => x.Devices).Returns(() => CreateMockDbSet(_dispositivos).Object);
        _context.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _usuario = new Mock<IUser>();
        _usuario.Setup(x => x.PersonaId).Returns(AdminId.ToString());

        _logger = new Mock<IAppLogger>();

        _permisos = new Mock<IRolePermissionService>();
        _permisos.Setup(x => x.GetUserActiveRolesAsync(AdminId))
                 .ReturnsAsync(new[] { "ADMIN" });
    }

    private CreateDeviceCommandHandler Handler() =>
        new(_context.Object, _usuario.Object, _logger.Object, _permisos.Object);

    private static CreateDeviceCommand Comando(string serie) => new()
    {
        Name = "Terminal de planta",
        PhysicalDeviceId = serie,
        DeviceType = "BIOMETRIC_TERMINAL",
    };

    private static Device DispositivoExistente(Guid tenantId) => new()
    {
        DeviceId = Guid.NewGuid(),
        TenantId = tenantId,
        PhysicalDeviceId = SerieRepetida,
        Name = "Ya registrado",
        DeviceType = "BIOMETRIC_TERMINAL",
    };

    /// <summary>
    /// El caso que fallaba: el serie esta tomado en OTRA empresa. Antes el chequeo no lo veia.
    /// </summary>
    [Test]
    public async Task RechazaUnSerieYaUsadoEnOtraEmpresa()
    {
        _dispositivos.Add(DispositivoExistente(OtraEmpresa));

        var resultado = await Handler().Handle(Comando(SerieRepetida), CancellationToken.None);

        resultado.IsSuccess.Should().BeFalse(
            "la clave alternativa es global: si esto pasara, el SaveChanges tiraria 2627");
        resultado.ErrorMessage.Should().Contain(SerieRepetida);
    }

    /// <summary>
    /// Y al rechazarlo NO puede decir de que empresa es: seria confirmarle a cualquiera que ese
    /// aparato existe en el sistema y en manos de quien.
    /// </summary>
    [Test]
    public async Task NoRevelaDeQueEmpresaEsElDispositivoAjeno()
    {
        _dispositivos.Add(DispositivoExistente(OtraEmpresa));

        var resultado = await Handler().Handle(Comando(SerieRepetida), CancellationToken.None);

        // Primero que haya rechazado: sin esto el test pasa solo porque no hay mensaje, que es
        // justo lo que pasaba con el bug (no encontraba el choque y creaba el dispositivo).
        resultado.IsSuccess.Should().BeFalse();
        resultado.ErrorMessage.Should().NotContain(OtraEmpresa.ToString());
        resultado.ErrorMessage.Should().NotContain("en esta organización",
            "ese texto es para el choque dentro de la propia empresa, y aca seria mentira");
    }

    /// <summary>
    /// Cuando el choque es dentro de su propia empresa el mensaje si puede ser concreto: el admin
    /// puede ir a buscar ese dispositivo y resolverlo solo.
    /// </summary>
    [Test]
    public async Task AvisaDistintoCuandoElChoqueEsEnLaPropiaEmpresa()
    {
        _dispositivos.Add(DispositivoExistente(MiEmpresa));

        var resultado = await Handler().Handle(Comando(SerieRepetida), CancellationToken.None);

        resultado.IsSuccess.Should().BeFalse();
        resultado.ErrorMessage.Should().Contain("en esta organización");
    }

    /// <summary>
    /// La guarda no puede volverse tan ancha que impida registrar un dispositivo nuevo.
    /// </summary>
    [Test]
    public async Task AceptaUnSerieLibre()
    {
        _dispositivos.Add(DispositivoExistente(OtraEmpresa));

        var resultado = await Handler().Handle(Comando("SERIE-NUEVA"), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(
            $"un serie libre tiene que entrar; fallo con: {resultado.ErrorMessage}");
    }

    // ---------- la otra mitad del ABM: editar ----------
    //
    // Create y Update validan el MISMO indice, asi que tienen que validarlo igual. Arreglar
    // solo uno deja el ABM partido: se da de alta bien y despues se rompe al editar.

    private UpdateDeviceCommandHandler HandlerDeEdicion() =>
        new(_context.Object, _usuario.Object, _logger.Object, _permisos.Object);

    private static UpdateDeviceCommand ComandoDeEdicion(Guid deviceId, string serie) => new()
    {
        DeviceId = deviceId,
        Name = "Terminal de planta",
        PhysicalDeviceId = serie,
        DeviceType = "BIOMETRIC_TERMINAL",
        IsActive = true,
    };

    [Test]
    public async Task AlEditarTambienRechazaUnSerieYaUsadoEnOtraEmpresa()
    {
        var mio = new Device
        {
            DeviceId = Guid.NewGuid(),
            TenantId = MiEmpresa,
            PhysicalDeviceId = "SERIE-PROPIA",
            Name = "El mio",
            DeviceType = "BIOMETRIC_TERMINAL",
        };
        _dispositivos.Add(mio);
        _dispositivos.Add(DispositivoExistente(OtraEmpresa));

        var resultado = await HandlerDeEdicion()
            .Handle(ComandoDeEdicion(mio.DeviceId, SerieRepetida), CancellationToken.None);

        resultado.IsSuccess.Should().BeFalse(
            "la clave alternativa es global: si esto pasara, el SaveChanges tiraria 2627");
        resultado.ErrorMessage.Should().NotContain(OtraEmpresa.ToString());
    }

    [Test]
    public async Task AlEditarAceptaUnSerieLibre()
    {
        var mio = new Device
        {
            DeviceId = Guid.NewGuid(),
            TenantId = MiEmpresa,
            PhysicalDeviceId = "SERIE-PROPIA",
            Name = "El mio",
            DeviceType = "BIOMETRIC_TERMINAL",
        };
        _dispositivos.Add(mio);
        _dispositivos.Add(DispositivoExistente(OtraEmpresa));

        var resultado = await HandlerDeEdicion()
            .Handle(ComandoDeEdicion(mio.DeviceId, "SERIE-NUEVA"), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(
            $"un serie libre tiene que entrar; fallo con: {resultado.ErrorMessage}");
    }

    // ---------- helpers de mock de DbSet (patron del proyecto) ----------

    private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> data) where T : class
    {
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(() => new TestAsyncEnumerator<T>(data.GetEnumerator()));

        mockSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(() => new TestAsyncQueryProvider<T>(data.AsQueryable().Provider));
        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(() => data.AsQueryable().Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(() => data.AsQueryable().ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(() => data.GetEnumerator());

        return mockSet;
    }

    internal class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
    {
        private readonly IQueryProvider _inner;
        internal TestAsyncQueryProvider(IQueryProvider inner) => _inner = inner;

        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => _inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var executionResult = typeof(IQueryProvider)
                .GetMethod(nameof(IQueryProvider.Execute), genericParameterCount: 1, types: new[] { typeof(Expression) })!
                .MakeGenericMethod(resultType)
                .Invoke(this, new object[] { expression });

            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType)
                .Invoke(null, new[] { executionResult })!;
        }
    }

    internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(Expression expression) : base(expression) { }

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    internal class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _inner;
        public TestAsyncEnumerator(IEnumerator<T> inner) => _inner = inner;

        public T Current => _inner.Current;
        public ValueTask DisposeAsync() { _inner.Dispose(); return ValueTask.CompletedTask; }
        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(_inner.MoveNext());
    }
}
