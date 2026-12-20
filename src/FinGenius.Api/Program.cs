using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, servicios, logger) => logger.ReadFrom.Services(servicios)
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .WriteTo.Console(new JsonFormatter()), preserveStaticLogger: true);
builder.Services.AgregarRegistroApi(builder.Configuration);
builder.Services.AgregarLlavero(builder.Configuration, builder.Environment);
builder.Services.AgregarAccesoApi();
builder.Services.AgregarCuentas();
builder.Services.AgregarCatalogo();
builder.Services.AgregarTransacciones();
builder.Services.AgregarRecuperacionApi();
builder.Services.AgregarAutenticacion();
builder.Services.AgregarGoogle(builder.Configuration);
builder.Services.AgregarLimiteRegistro();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<FinGeniusDbContext>(opciones =>
    FinGeniusDbContext.Configurar(opciones, builder.Configuration.GetConnectionString("FinGenius")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:FinGenius.")));

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        if (ProteccionOrigen.EsRutaPrivada(context.Request.Path))
        {
            context.Response.Headers.CacheControl = "no-store";
        }
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = error => error is System.Security.Cryptography.CryptographicException
        ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status500InternalServerError
});
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseStatusCodePages();
app.UsarProteccionOrigen();
app.UseRateLimiter();
app.MapearIdentidad();
app.UseAuthentication();
app.UseAuthorization();
app.MapearAcceso();
app.MapearCuentas();
app.MapearCatalogo();
app.MapearTransacciones();
app.MapearRecuperacion();
app.MapearGoogle();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGroup("/api").MapGet("/salud", () => TypedResults.Ok(new { estado = "ok" }));
app.Run();

public partial class Program;
