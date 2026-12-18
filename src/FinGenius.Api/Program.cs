using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, servicios, logger) => logger.ReadFrom.Services(servicios)
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .WriteTo.Console(new JsonFormatter()), preserveStaticLogger: true);
builder.Services.AgregarRegistroApi(builder.Configuration);
builder.Services.AgregarLlavero(builder.Configuration, builder.Environment);
builder.Services.AgregarAccesoApi();
builder.Services.AgregarAutenticacion();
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
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseStatusCodePages();
app.UsarProteccionOrigen();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapearIdentidad();
app.MapearAcceso();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGroup("/api").MapGet("/salud", () => TypedResults.Ok(new { estado = "ok" }));
app.Run();

public partial class Program;
