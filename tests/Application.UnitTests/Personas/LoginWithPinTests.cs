using CleanArchitecture.Application.Common.Seguridad;
using System.Linq.Expressions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Commands.LoginPersona;
using CleanArchitecture.Application.Personas.Commands.LoginWithPin;
using CleanArchitecture.Application.Personas.Dtos;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Personas;

/// <summary>
/// Volver a entrar con el PIN. Task 030.
///
/// Por que importa: el JWT dura 60 minutos y no hay refresh. Sin este camino, quien se
/// activo con un codigo queda afuera para siempre una hora despues — no tiene mail ni
/// contrasena con que volver. Es el agujero que dejaba la activacion a mitad de camino.
///
/// Es un endpoint ANONIMO que recibe documento + PIN, asi que lo que se cuida aca es la
/// puerta: el vinculo con el dispositivo, el freno de fuerza bruta y que los mensajes no
/// filtren informacion.
/// </summary>
[TestFixture]
public class LoginWithPinTests
{
    private const string Documento = "30123456";
    private const string Dispositivo = "device-de-pedro";
    private const string PinCorrecto = "hash-del-pin-correcto";

    private static readonly Guid PersonaId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private Mock<IApplicationDbContext> _context = null!;
    private Mock<IAppLogger> _logger = null!;
    private Mock<ISender> _sender = null!;
    private List<PersonAuthMethod> _metodos = null!;
    private Persona _persona = null!;
    private int _sesionesArmadas;

    [SetUp]
    public void SetUp()
    {
        _sesionesArmadas = 0;

        _persona = new Persona
        {
            PersonaId = PersonaId,
            TenantId = TenantId,
            DocumentNumber = Documento,
            DeviceAssignedId = Dispositivo,
            FirstName = "Pedro",
            LastName = "Gomez",
            IsActive = true,
            EnrollmentStatus = EnrollmentStatus.Enrolled,
            // Guardado como lo guarda el servidor: con SU hash arriba de lo que manda el
            // cliente. Antes la fixture guardaba el valor del cliente tal cual, que era
            // exactamente el problema (ver HashDePin).
            PinCode = HashDePin.Proteger(PinCorrecto),
        };

        _metodos = new List<PersonAuthMethod>();

        _context = new Mock<IApplicationDbContext>();
        _context.Setup(x => x.Personas).Returns(CreateMockDbSet(new List<Persona> { _persona }).Object);

        var metodosSet = CreateMockDbSet(_metodos);
        metodosSet.Setup(s => s.Add(It.IsAny<PersonAuthMethod>()))
                  .Callback<PersonAuthMethod>(m => _metodos.Add(m));
        _context.Setup(x => x.PersonAuthMethods).Returns(metodosSet.Object);
        _context.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _logger = new Mock<IAppLogger>();

        _sender = new Mock<ISender>();
        _sender.Setup(s => s.Send(It.IsAny<LoginPersonaCommand>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new PersonaLoginResultDto { Success = true, Token = "token-de-sesion" })
               .Callback(() => _sesionesArmadas++);
    }

    private Task<PersonaLoginResultDto> Entrar(
        string? documento = Documento,
        string? pin = PinCorrecto,
        string? dispositivo = Dispositivo)
        => new LoginWithPinCommandHandler(_context.Object, _logger.Object, _sender.Object)
            .Handle(new LoginWithPinCommand
            {
                Documento = documento,
                PinCode = pin,
                PhysicalDeviceId = dispositivo,
            }, CancellationToken.None);

    private PersonAuthMethod Registro => _metodos.Single();

    // ---------- lo guardado no es credencial ----------

    /// <summary>
    /// Copiar el valor de la columna PinCode y mandarlo como si fuera el PIN no tiene que
    /// funcionar. Mientras el servidor guardaba el hash del cliente tal cual, eso SI entraba:
    /// leer la base alcanzaba para fichar como cualquiera.
    /// </summary>
    [Test]
    public async Task LoginPin_ElValorGuardadoEnLaBaseNoSirveParaEntrar()
    {
        var r = await Entrar(pin: _persona.PinCode);

        r.Success.Should().BeFalse("el contenido de la columna no es una credencial");
    }

    // ---------- camino feliz ----------

    [Test]
    public async Task LoginPin_ConPinCorrecto_DevuelveToken()
    {
        var r = await Entrar();

        r.Success.Should().BeTrue(r.ErrorMessage);
        r.Token.Should().Be("token-de-sesion");
    }

    [Test]
    public async Task LoginPin_ArmaLaSesionConElMismoCodigoQueElLogin()
    {
        // Si se duplicara, el movil veria cosas distintas segun como entro.
        await Entrar();

        _sesionesArmadas.Should().Be(1);
        _sender.Verify(s => s.Send(
            It.Is<LoginPersonaCommand>(c => c.PhysicalDeviceId == Dispositivo),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---------- la puerta ----------

    [Test]
    public async Task LoginPin_ConPinIncorrecto_SeRechaza()
    {
        var r = await Entrar(pin: "hash-equivocado");

        r.Success.Should().BeFalse();
        _sesionesArmadas.Should().Be(0);
    }

    [Test]
    public async Task LoginPin_DesdeOtroDispositivo_SeRechaza()
    {
        // El PIN esta hasheado contra el id del celular, asi que el mismo PIN desde otro
        // telefono no deberia servir ni aunque alguien copiara el hash.
        var r = await Entrar(dispositivo: "device-robado");

        r.Success.Should().BeFalse();
        _sesionesArmadas.Should().Be(0);
    }

    [Test]
    public async Task LoginPin_PersonaNoEnrolada_SeRechaza()
    {
        _persona.EnrollmentStatus = EnrollmentStatus.Pending;

        var r = await Entrar();

        r.Success.Should().BeFalse();
    }

    [Test]
    public async Task LoginPin_PersonaInactiva_SeRechaza()
    {
        _persona.IsActive = false;

        var r = await Entrar();

        r.Success.Should().BeFalse();
    }

    [Test]
    public async Task LoginPin_ElMensajeDeErrorNoDistingueQueFallo()
    {
        // Distinguir "ese documento no existe" de "el PIN esta mal" le confirma a quien
        // prueba que tiene medio par valido.
        var porDocumento = await Entrar(documento: "99999999");
        var porPin = await Entrar(pin: "hash-equivocado");

        porDocumento.ErrorMessage.Should().Be(porPin.ErrorMessage);
    }

    // ---------- freno de fuerza bruta ----------

    [Test]
    public async Task LoginPin_TrasVariosFallos_SeBloquea()
    {
        // Un PIN de 6 digitos son un millon de combinaciones, scripteables desde el celular.
        for (var i = 0; i < LoginWithPinCommandHandler.IntentosAntesDeBloquear; i++)
        {
            await Entrar(pin: "hash-equivocado");
        }

        Registro.LockedUntil.Should().NotBeNull();
        Registro.LockedUntil.Should().BeCloseTo(
            DateTime.UtcNow.Add(LoginWithPinCommandHandler.DuracionDelBloqueo),
            TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task LoginPin_BloqueoVigente_RechazaAunqueElPinSeaCorrecto()
    {
        _metodos.Add(new PersonAuthMethod
        {
            Id = Guid.NewGuid(),
            PersonaId = PersonaId,
            TenantId = TenantId,
            AuthMethod = AuthenticationMethod.Code,
            LockedUntil = DateTime.UtcNow.AddMinutes(10),
        });

        var r = await Entrar();

        r.Success.Should().BeFalse();
        r.ErrorMessage.Should().Contain("minutos", "al duenio del telefono hay que decirle cuanto esperar");
        _sesionesArmadas.Should().Be(0);
    }

    [Test]
    public async Task LoginPin_ElBloqueoEsTemporal_NoPermanente()
    {
        // Dejar a alguien afuera para siempre por tipear mal su propio PIN convierte un
        // olvido en un llamado al dueno y una visita nuestra.
        _metodos.Add(new PersonAuthMethod
        {
            Id = Guid.NewGuid(),
            PersonaId = PersonaId,
            TenantId = TenantId,
            AuthMethod = AuthenticationMethod.Code,
            LockedUntil = DateTime.UtcNow.AddMinutes(-1),   // ya vencio
            FailedAttempts = 0,
        });

        var r = await Entrar();

        r.Success.Should().BeTrue(r.ErrorMessage);
    }

    [Test]
    public async Task LoginPin_PinCorrecto_LimpiaElContador()
    {
        // Sin esto, ocho errores acumulados a lo largo de meses terminarian bloqueando a
        // alguien que siempre entro bien.
        _metodos.Add(new PersonAuthMethod
        {
            Id = Guid.NewGuid(),
            PersonaId = PersonaId,
            TenantId = TenantId,
            AuthMethod = AuthenticationMethod.Code,
            FailedAttempts = LoginWithPinCommandHandler.IntentosAntesDeBloquear - 1,
        });

        await Entrar();

        Registro.FailedAttempts.Should().Be(0);
        Registro.LockedUntil.Should().BeNull();
    }

    [Test]
    public async Task LoginPin_SinDatos_SeRechazaSinTocarLaBase()
    {
        var r = await Entrar(documento: "", pin: "", dispositivo: "");

        r.Success.Should().BeFalse();
        _metodos.Should().BeEmpty();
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
                .Invoke(_inner, new object[] { expression });

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType)
                .Invoke(null, new[] { executionResult })!;
        }
    }

    internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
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
        public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());
        public ValueTask DisposeAsync() { _inner.Dispose(); return new ValueTask(); }
    }
}
