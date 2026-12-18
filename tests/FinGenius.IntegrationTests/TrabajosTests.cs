using FinGenius.Infrastructure;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;

namespace FinGenius.IntegrationTests;

[Collection<ColeccionPostgres>]
[Trait("Categoria", "Docker")]
public sealed class TrabajosTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cliente_encola_identificador_y_worker_lo_procesa()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:Trabajos"] = postgres.ConexionTrabajos;
        var clientes = new ServiceCollection();
        clientes.AddLogging();
        clientes.AgregarClienteTrabajos(builder.Configuration, typeof(TrabajoDePrueba));
        using var api = clientes.BuildServiceProvider();
        var esperado = Guid.NewGuid();
        api.GetRequiredService<IBackgroundJobClient>().Enqueue<TrabajoDePrueba>(t => t.Ejecutar(esperado, CancellationToken.None));

        var recibido = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        builder.Services.AddSingleton(recibido);
        builder.Services.AgregarServidorTrabajos(builder.Configuration, typeof(TrabajoDePrueba));
        using var worker = builder.Build();
        await worker.StartAsync(Ct);
        try
        {
            Assert.Equal(esperado, await recibido.Task.WaitAsync(TimeSpan.FromSeconds(60), Ct));
        }
        finally
        {
            await worker.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task Roles_de_trabajos_y_negocio_estan_aislados()
    {
        await using var trabajos = new NpgsqlConnection(postgres.ConexionTrabajos);
        await trabajos.OpenAsync(Ct);
        await using var consulta = new NpgsqlCommand("SELECT id FROM public.usuario LIMIT 1", trabajos);
        var error = await Assert.ThrowsAsync<PostgresException>(() => consulta.ExecuteScalarAsync(Ct));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);

        await using var app = postgres.App();
        Assert.False(await app.Database.SqlQuery<bool>($"""
            SELECT has_schema_privilege(current_user, 'hangfire', 'USAGE') AS "Value"
            """).SingleAsync(Ct));
    }

    public sealed class TrabajoDePrueba(TaskCompletionSource<Guid> recibido)
    {
        public Task Ejecutar(Guid id, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            recibido.TrySetResult(id);
            return Task.CompletedTask;
        }
    }
}
