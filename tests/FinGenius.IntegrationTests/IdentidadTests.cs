using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace FinGenius.IntegrationTests;

[Trait("Categoria", "Docker")]
public sealed class IdentidadTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task App_guarda_y_lee_usuario()
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        db.ChangeTracker.Clear();
        var leido = await db.Usuarios.SingleAsync(x => x.Id == usuario.Id, Ct);
        Assert.Equal(usuario.Correo, leido.Correo);
        Assert.Equal(EstadoUsuario.PendienteCorreo, leido.Estado);
    }

    [Fact]
    public async Task Correo_es_unico()
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => InsertarUsuario(db, usuario.Correo));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData("UPDATE usuario SET hash_contrasena = NULL, sujeto_google = NULL", "ck_usuario_credencial")]
    [InlineData("UPDATE usuario SET correo = upper(correo)", "ck_usuario_correo")]
    [InlineData("UPDATE usuario SET estado = 'otro'", "ck_usuario_estado")]
    [InlineData("UPDATE usuario SET intentos_fallidos = -1", "ck_usuario_intentos_fallidos")]
    public async Task Base_rechaza_usuario_invalido(string sentencia, string restriccion)
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await InsertarUsuario(db);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sentencia, Ct));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(restriccion, error.ConstraintName);
    }

    [Fact]
    public async Task Token_hash_es_unico()
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        var reloj = TimeProvider.System;
        var hash = Guid.NewGuid().ToString("N");
        TokenAcceso NuevoToken() => new(usuario.Id, TipoToken.TotpUsado, hash, reloj.GetUtcNow().AddMinutes(1), reloj);
        db.TokensAcceso.Add(NuevoToken());
        await db.SaveChangesAsync(Ct);
        db.TokensAcceso.Add(NuevoToken());
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData("DELETE FROM usuario")]
    [InlineData("TRUNCATE auditoria")]
    [InlineData("UPDATE auditoria SET motivo = NULL")]
    [InlineData("CREATE TABLE public.intrusa (id integer)")]
    [InlineData("DELETE FROM historial_migraciones")]
    public async Task App_carece_del_permiso(string sentencia)
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sentencia, Ct));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Theory]
    [InlineData("UPDATE auditoria SET motivo = NULL")]
    [InlineData("DELETE FROM auditoria")]
    [InlineData("TRUNCATE auditoria")]
    public async Task Trigger_protege_auditoria_del_dueno(string sentencia)
    {
        await using var db = postgres.Migrador();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        db.Auditorias.Add(new Auditoria("prueba", "usuario", TimeProvider.System));
        await db.SaveChangesAsync(Ct);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sentencia, Ct));
        Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
    }

    [Fact]
    public async Task Migracion_reversible_y_modelo_actualizado()
    {
        await using var db = postgres.Migrador();
        Assert.False(db.Database.HasPendingModelChanges());
        var migraciones = db.GetService<IMigrator>();
        await migraciones.MigrateAsync(Migration.InitialDatabase, Ct);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync(Ct));
        await migraciones.MigrateAsync(cancellationToken: Ct);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync(Ct));
        await using var app = postgres.App();
        await using var tx = await app.Database.BeginTransactionAsync(Ct);
        await InsertarUsuario(app);
    }

    private static async Task<Usuario> InsertarUsuario(FinGeniusDbContext db, string? correo = null)
    {
        var usuario = new Usuario(correo ?? $"{Guid.NewGuid():N}@example.test", "Prueba", "hash", null,
            "es", Tema.Sistema, PlanUsuario.Gratuito, EstadoUsuario.PendienteCorreo, "v1", TimeProvider.System);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(Ct);
        return usuario;
    }
}
