using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace FinGenius.IntegrationTests;

[CollectionDefinition]
public sealed class ColeccionPostgres : ICollectionFixture<PostgresFixture>;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly string _claveMigrador = NuevaClave();
    private readonly string _claveApp = NuevaClave();
    private readonly string _claveTrabajos = NuevaClave();
    private readonly PostgreSqlContainer _postgres;

    public PostgresFixture()
    {
        var init = DirectoryPath.Of(Path.Combine(AppContext.BaseDirectory, "db", "init"));
        _postgres = new PostgreSqlBuilder("postgres:16")
            .WithDatabase("fingenius")
            .WithUsername("inicializador")
            .WithPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)))
            .WithEnvironment("FINGENIUS_MIGRADOR_PASSWORD", _claveMigrador)
            .WithEnvironment("FINGENIUS_APP_PASSWORD", _claveApp)
            .WithEnvironment("FINGENIUS_TRABAJOS_PASSWORD", _claveTrabajos)
            .WithResourceMapping(init, DirectoryPath.Of("/docker-entrypoint-initdb.d/"))
            .Build();
    }

    public async ValueTask InitializeAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await _postgres.StartAsync(ct);
        await using var db = Migrador();
        await db.Database.MigrateAsync(ct);
    }

    public ValueTask DisposeAsync() => _postgres.DisposeAsync();

    public FinGeniusDbContext Migrador() => Contexto("fingenius_migrador", _claveMigrador);
    public FinGeniusDbContext App() => Contexto("fingenius_app", _claveApp);

    public string ConexionApp => Conexion("fingenius_app", _claveApp);
    public string ConexionTrabajos => Conexion("fingenius_trabajos", _claveTrabajos);

    private FinGeniusDbContext Contexto(string rol, string clave)
    {
        var opciones = new DbContextOptionsBuilder<FinGeniusDbContext>();
        FinGeniusDbContext.Configurar(opciones, Conexion(rol, clave));
        return new FinGeniusDbContext(opciones.Options);
    }

    private string Conexion(string rol, string clave) => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
    {
        Username = rol,
        Password = clave
    }.ConnectionString;

    private static string NuevaClave() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "';$";
}
