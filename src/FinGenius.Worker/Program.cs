using FinGenius.Infrastructure;
using Serilog;
using Serilog.Formatting.Json;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSerilog((_, logger) => logger.WriteTo.Console(new JsonFormatter()), preserveStaticLogger: true);
builder.Services.AddDbContext<FinGeniusDbContext>(opciones =>
    FinGeniusDbContext.Configurar(opciones, builder.Configuration.GetConnectionString("FinGenius")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:FinGenius.")));
builder.Services.AgregarCorreo(builder.Configuration, builder.Environment);
builder.Services.AgregarServidorTrabajos(builder.Configuration);
using var host = builder.Build();
await host.RunAsync();
