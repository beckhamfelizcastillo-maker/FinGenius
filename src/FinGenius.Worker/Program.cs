using FinGenius.Application;
using FinGenius.Infrastructure;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSerilog((_, logger) => logger
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .WriteTo.Console(new JsonFormatter()), preserveStaticLogger: true);
builder.Services.AddDbContext<FinGeniusDbContext>(opciones =>
    FinGeniusDbContext.Configurar(opciones, builder.Configuration.GetConnectionString("FinGenius")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:FinGenius.")));
builder.Services.AgregarCorreo(builder.Configuration, builder.Environment);
builder.Services.AgregarRegistroWorker(builder.Configuration);
builder.Services.AgregarAccesoWorker();
builder.Services.AgregarRecuperacionWorker(builder.Configuration, builder.Environment);
using var host = builder.Build();

// Uso de soporte: FinGenius.Worker desbloquear --correo persona@dominio --motivo "Cómo se verificó la identidad"
if (args is ["desbloquear", ..])
{
    if (builder.Configuration["correo"] is not { Length: > 0 } correo || string.IsNullOrWhiteSpace(builder.Configuration["motivo"]))
    {
        Console.Error.WriteLine("Indica --correo y --motivo.");
        return 2;
    }

    await using var ambito = host.Services.CreateAsyncScope();
    var hecho = await ambito.ServiceProvider.GetRequiredService<DesbloquearCuenta>()
        .Ejecutar(correo, builder.Configuration["motivo"]!, CancellationToken.None);
    Console.WriteLine(hecho ? "Cuenta desbloqueada." : "No hay ninguna cuenta bloqueada con ese correo.");
    return hecho ? 0 : 1;
}

await host.RunAsync();
return 0;
