using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace FinGenius.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly string _claveMigrador = NuevaClave();
    private readonly string _claveApp = NuevaClave();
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

    private FinGeniusDbContext Contexto(string rol, string clave)
    {
        var conexion = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Username = rol,
            Password = clave
        };
        var opciones = new DbContextOptionsBuilder<FinGeniusDbContext>();
        FinGeniusDbContext.Configurar(opciones, conexion.ConnectionString);
        return new FinGeniusDbContext(opciones.Options);
    }

    private static string NuevaClave() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "';$";
}
