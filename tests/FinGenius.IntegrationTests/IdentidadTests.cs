using FinGenius.Domain;
using FinGenius.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace FinGenius.IntegrationTests;

[Collection<ColeccionPostgres>]
[Trait("Categoria", "Docker")]
public sealed class IdentidadTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(EstadoUsuario.PendienteCorreo, Tema.Sistema, PlanUsuario.Gratuito, "pendiente_correo/sistema/gratuito")]
    [InlineData(EstadoUsuario.PendienteMfa, Tema.Oscuro, PlanUsuario.Profesional, "pendiente_mfa/oscuro/profesional")]
    [InlineData(EstadoUsuario.Activo, Tema.Claro, PlanUsuario.Gratuito, "activo/claro/gratuito")]
    [InlineData(EstadoUsuario.Desactivado, Tema.Sistema, PlanUsuario.Profesional, "desactivado/sistema/profesional")]
    public async Task App_persiste_los_catalogos_de_usuario(EstadoUsuario estado, Tema tema, PlanUsuario plan, string valores)
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db, estado: estado, tema: tema, plan: plan);
        var guardado = await db.Database.SqlQuery<string>($"""
            SELECT concat_ws('/', estado, tema, plan) AS "Value" FROM usuario WHERE id = {usuario.Id}
            """).SingleAsync(Ct);
        Assert.Equal(valores, guardado);
        db.ChangeTracker.Clear();
        var leido = await db.Usuarios.SingleAsync(x => x.Id == usuario.Id, Ct);
        Assert.Equal(usuario.Correo, leido.Correo);
        Assert.Equal(usuario.Nombre, leido.Nombre);
        Assert.Equal((estado, tema, plan), (leido.Estado, leido.Tema, leido.Plan));
    }

    [Fact]
    public async Task Correo_es_unico()
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => InsertarUsuario(db, usuario.Correo));
        var causa = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, causa.SqlState);
        Assert.Equal("ix_usuario_correo", causa.ConstraintName);
    }

    [Theory]
    [InlineData("UPDATE usuario SET hash_contrasena = NULL, sujeto_google = NULL", "ck_usuario_credencial")]
    [InlineData("UPDATE usuario SET correo = upper(correo)", "ck_usuario_correo")]
    [InlineData("UPDATE usuario SET estado = 'otro'", "ck_usuario_estado")]
    [InlineData("UPDATE usuario SET tema = 'otro'", "ck_usuario_tema")]
    [InlineData("UPDATE usuario SET plan = 'otro'", "ck_usuario_plan")]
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

    [Theory]
    [InlineData("UPDATE configuracion_seguridad SET metodo_mfa = 'otro'", "ck_configuracion_seguridad_metodo_mfa")]
    [InlineData("UPDATE token_acceso SET tipo = 'otro'", "ck_token_acceso_tipo")]
    public async Task Base_rechaza_catalogos_de_seguridad_invalidos(string sentencia, string restriccion)
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        db.Add(new ConfiguracionSeguridad(usuario.Id, MetodoMfa.Totp, 0));
        db.Add(NuevoToken(usuario.Id, TipoToken.MfaAlta));
        await db.SaveChangesAsync(Ct);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sentencia, Ct));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(restriccion, error.ConstraintName);
    }

    [Theory]
    [InlineData(TipoToken.VerificarCorreo, "verificar_correo")]
    [InlineData(TipoToken.MfaAlta, "mfa_alta")]
    [InlineData(TipoToken.MfaLogin, "mfa_login")]
    [InlineData(TipoToken.Recuperacion, "recuperacion")]
    [InlineData(TipoToken.TotpUsado, "totp_usado")]
    [InlineData(TipoToken.CorreoFallo, "correo_fallo")]
    public async Task App_persiste_el_tipo_de_token(TipoToken tipo, string texto)
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        var token = NuevoToken(usuario.Id, tipo);
        db.Add(token);
        await db.SaveChangesAsync(Ct);
        Assert.Equal(texto, await db.Database.SqlQuery<string>($"""
            SELECT tipo AS "Value" FROM token_acceso WHERE id = {token.Id}
            """).SingleAsync(Ct));
        db.ChangeTracker.Clear();
        Assert.Equal(tipo, (await db.TokensAcceso.SingleAsync(x => x.Id == token.Id, Ct)).Tipo);
    }

    [Fact]
    public async Task App_opera_en_las_cinco_tablas()
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var usuario = await InsertarUsuario(db);
        var sesion = new Sesion(usuario.Id, "hash", "equipo", TimeProvider.System);
        var token = NuevoToken(usuario.Id, TipoToken.MfaAlta);
        var configuracion = new ConfiguracionSeguridad(usuario.Id, MetodoMfa.Totp, 0);
        db.AddRange(sesion, token, configuracion);
        await db.SaveChangesAsync(Ct);
        db.Add(new Auditoria("prueba", "usuario", TimeProvider.System, actorUsuarioId: usuario.Id));
        Assert.Equal(1, await db.SaveChangesAsync(Ct));
        Assert.Equal("totp", await db.Database.SqlQuery<string>($"""
            SELECT metodo_mfa AS "Value" FROM configuracion_seguridad WHERE id = {configuracion.Id}
            """).SingleAsync(Ct));
        Assert.Equal(1, await db.Database.ExecuteSqlAsync($"UPDATE usuario SET nombre = 'Cambio' WHERE id = {usuario.Id}", Ct));
        Assert.Equal(1, await db.Database.ExecuteSqlAsync($"UPDATE sesion SET revocada_en = inicio WHERE id = {sesion.Id}", Ct));
        Assert.Equal(1, await db.Database.ExecuteSqlAsync($"UPDATE token_acceso SET usado_en = creado_en WHERE id = {token.Id}", Ct));
        Assert.Equal(1, await db.Database.ExecuteSqlAsync($"UPDATE configuracion_seguridad SET version_credencial = 1 WHERE id = {configuracion.Id}", Ct));
        db.ChangeTracker.Clear();
        Assert.Equal("Cambio", (await db.Usuarios.SingleAsync(x => x.Id == usuario.Id, Ct)).Nombre);
        Assert.NotNull((await db.Sesiones.SingleAsync(x => x.Id == sesion.Id, Ct)).RevocadaEn);
        Assert.NotNull((await db.TokensAcceso.SingleAsync(x => x.Id == token.Id, Ct)).UsadoEn);
        var leida = await db.ConfiguracionesSeguridad.SingleAsync(x => x.Id == configuracion.Id, Ct);
        Assert.Equal((MetodoMfa.Totp, 1), (leida.MetodoMfa, leida.VersionCredencial));
    }

    [Theory]
    [InlineData("UPDATE token_acceso SET token_hash = 'compartido' WHERE usuario_id = {0}", "ix_token_acceso_token_hash")]
    [InlineData("UPDATE sesion SET token_hash = 'compartido' WHERE usuario_id = {0}", "ix_sesion_token_hash")]
    [InlineData("UPDATE configuracion_seguridad SET usuario_id = {1} WHERE usuario_id = {0}", "ix_configuracion_seguridad_usuario_id")]
    [InlineData("UPDATE usuario SET sujeto_google = 'sujeto' WHERE id = {0}", "ix_usuario_sujeto_google")]
    public async Task Base_rechaza_duplicados(string sentencia, string indice)
    {
        await using var db = postgres.App();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var primero = await InsertarUsuario(db, sujetoGoogle: "sujeto");
        var otro = await InsertarUsuario(db);
        db.AddRange(NuevoToken(primero.Id, TipoToken.TotpUsado, "compartido"), NuevoToken(otro.Id, TipoToken.Recuperacion),
            new Sesion(primero.Id, "compartido", "equipo", TimeProvider.System), new Sesion(otro.Id, "otro", "equipo", TimeProvider.System),
            new ConfiguracionSeguridad(primero.Id, MetodoMfa.Totp, 0), new ConfiguracionSeguridad(otro.Id, MetodoMfa.Totp, 1));
        await db.SaveChangesAsync(Ct);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sentencia, [otro.Id, primero.Id], Ct));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(indice, error.ConstraintName);
    }

    [Theory]
    [InlineData("usuario", "INSERT,SELECT,UPDATE")]
    [InlineData("sesion", "INSERT,SELECT,UPDATE")]
    [InlineData("token_acceso", "INSERT,SELECT,UPDATE")]
    [InlineData("configuracion_seguridad", "INSERT,SELECT,UPDATE")]
    [InlineData("auditoria", "INSERT")]
    [InlineData("cuenta_financiera", "INSERT,SELECT,UPDATE")]
    [InlineData("categoria", "INSERT,SELECT,UPDATE")]
    [InlineData("etiqueta", "INSERT,SELECT,UPDATE")]
    [InlineData("transaccion", "INSERT,SELECT,UPDATE")]
    [InlineData("transaccion_etiqueta", "INSERT,SELECT,UPDATE")]
    [InlineData("parte_transaccion", "INSERT,SELECT,UPDATE")]
    [InlineData("historial_transaccion", "SELECT")]
    [InlineData("registro_historial", "INSERT")]
    [InlineData("historial_migraciones", "")]
    public async Task App_solo_tiene_los_permisos_de_tabla_previstos(string tabla, string esperados)
    {
        await using var db = postgres.App();
        var permisos = await db.Database.SqlQuery<string>($"""
            SELECT permiso AS "Value"
            FROM unnest(ARRAY['SELECT','INSERT','UPDATE','DELETE','TRUNCATE','REFERENCES','TRIGGER']) AS p(permiso)
            WHERE has_table_privilege(current_user, {"public." + tabla}, permiso)
            """).ToArrayAsync(Ct);
        Assert.Equal(esperados.Split(',', StringSplitOptions.RemoveEmptyEntries), permisos.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("DELETE FROM usuario")]
    [InlineData("SELECT motivo FROM auditoria")]
    [InlineData("TRUNCATE auditoria")]
    [InlineData("UPDATE auditoria SET motivo = NULL")]
    [InlineData("CREATE TABLE public.intrusa (id integer)")]
    [InlineData("CREATE TEMP TABLE intrusa (id integer)")]
    [InlineData("CREATE SCHEMA intrusa")]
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
    [InlineData("UPDATE registro_historial SET accion = 'editar'")]
    [InlineData("DELETE FROM registro_historial")]
    [InlineData("TRUNCATE registro_historial")]
    public async Task Trigger_protege_auditoria_e_historial_del_dueno(string sentencia)
    {
        await using var db = postgres.Migrador();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        db.Auditorias.Add(new Auditoria("prueba", "usuario", TimeProvider.System));
        await db.SaveChangesAsync(Ct);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sentencia, Ct));
        Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
    }

    [Fact]
    public async Task Migraciones_reversibles()
    {
        await using var db = postgres.Migrador();
        var migraciones = db.GetService<IMigrator>();
        await migraciones.MigrateAsync(Migration.InitialDatabase, Ct);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync(Ct));
        await migraciones.MigrateAsync(cancellationToken: Ct);
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync(Ct));
        await using var app = postgres.App();
        await using var tx = await app.Database.BeginTransactionAsync(Ct);
        await InsertarUsuario(app);
    }

    private static TokenAcceso NuevoToken(Guid usuarioId, TipoToken tipo, string? hash = null) =>
        new(usuarioId, tipo, hash ?? Guid.NewGuid().ToString("N"), TimeProvider.System.GetUtcNow().AddHours(1), TimeProvider.System);

    private static async Task<Usuario> InsertarUsuario(FinGeniusDbContext db, string? correo = null,
        EstadoUsuario estado = EstadoUsuario.PendienteCorreo, Tema tema = Tema.Sistema, PlanUsuario plan = PlanUsuario.Gratuito,
        string? sujetoGoogle = null)
    {
        var usuario = new Usuario(correo ?? $"{Guid.NewGuid():N}@example.test", new string('a', 119) + "𠮷", "hash", sujetoGoogle,
            "es", tema, plan, estado, "v1", TimeProvider.System);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(Ct);
        return usuario;
    }
}
