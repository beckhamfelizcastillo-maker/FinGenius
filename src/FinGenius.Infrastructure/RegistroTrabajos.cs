using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;

namespace FinGenius.Infrastructure;

public static class RegistroTrabajos
{
    public static void AgregarClienteTrabajos(this IServiceCollection servicios, IConfiguration configuracion,
        params Type[] trabajosPermitidos)
    {
        var tipos = trabajosPermitidos.Append(typeof(Guid)).Append(typeof(CancellationToken))
            .ToDictionary(t => t.FullName!, StringComparer.Ordinal);
        servicios.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseTypeSerializer(t => t.FullName!)
            .UseTypeResolver(nombre => tipos.TryGetValue(nombre, out var tipo)
                ? tipo : throw new InvalidOperationException("Tipo de trabajo o parámetro no permitido."))
            .UseSerializerSettings(new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None })
            .UseFilter(new AutomaticRetryAttribute { Attempts = 3 })
            .UsePostgreSqlStorage(pg => pg.UseNpgsqlConnection(configuracion.GetConnectionString("Trabajos")
                ?? throw new InvalidOperationException("Falta ConnectionStrings:Trabajos.")),
                new PostgreSqlStorageOptions { SchemaName = "hangfire" }));
    }

    public static void AgregarServidorTrabajos(this IServiceCollection servicios, IConfiguration configuracion,
        params Type[] trabajosPermitidos)
    {
        servicios.AgregarClienteTrabajos(configuracion, trabajosPermitidos);
        servicios.AddHangfireServer(opciones => opciones.ShutdownTimeout = TimeSpan.FromSeconds(20));
    }
}
