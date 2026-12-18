namespace FinGenius.Domain;

public sealed class Usuario
{
    private Usuario() { }

    public Usuario(string correo, string nombre, string? hashContrasena, string? sujetoGoogle,
        string idioma, Tema tema, PlanUsuario plan, EstadoUsuario estado, string terminosVersion,
        TimeProvider reloj, string? fotoRef = null)
    {
        Id = Guid.NewGuid();
        Correo = Validacion.Texto(correo, 254);
        if (Correo != Correo.Trim())
        {
            throw new ArgumentException("El correo no debe tener espacios al inicio ni al final.", nameof(correo));
        }

        if (Correo != Correo.ToLowerInvariant())
        {
            throw new ArgumentException("El correo debe estar en minúsculas.", nameof(correo));
        }

        if (hashContrasena is null && sujetoGoogle is null)
        {
            throw new ArgumentException("Se requiere una contraseña o un sujeto de Google.");
        }

        Nombre = Validacion.Texto(nombre, 120);
        HashContrasena = Validacion.Opcional(hashContrasena, 255);
        SujetoGoogle = Validacion.Opcional(sujetoGoogle, 255);
        FotoRef = Validacion.Opcional(fotoRef, 255);
        Idioma = Validacion.Texto(idioma, 5);
        Tema = Validacion.Catalogo(tema);
        Plan = Validacion.Catalogo(plan);
        Estado = Validacion.Catalogo(estado);
        TerminosVersion = Validacion.Texto(terminosVersion, 24);
        RegistradoEn = reloj.GetUtcNow();
        AceptoTerminosEn = RegistradoEn;
    }

    public void ReemplazarRegistro(string nombre, string hash, string version, TimeProvider reloj)
    {
        ExigirPendiente();
        var nombreValido = Validacion.Texto(nombre, 120);
        var hashValido = Validacion.Texto(hash, 255);
        TerminosVersion = Validacion.Texto(version, 24);
        Nombre = nombreValido;
        HashContrasena = hashValido;
        AceptoTerminosEn = reloj.GetUtcNow();
    }

    public void VerificarCorreo(TimeProvider reloj)
    {
        ExigirPendiente();
        VerificadoEn = reloj.GetUtcNow();
        Estado = EstadoUsuario.PendienteMfa;
    }

    public const int MaximoIntentos = 3;

    public void ActivarMfa()
    {
        if (Estado != EstadoUsuario.PendienteMfa)
            throw new InvalidOperationException("Se requiere una cuenta pendiente de activar el segundo factor.");
        Estado = EstadoUsuario.Activo;
    }

    /// <summary>Devuelve true solo cuando este fallo bloquea la cuenta.</summary>
    public bool RegistrarFallo(TimeProvider reloj)
    {
        if (BloqueadoEn is not null)
            return false;
        IntentosFallidos++;
        if (IntentosFallidos < MaximoIntentos)
            return false;
        BloqueadoEn = reloj.GetUtcNow();
        return true;
    }

    /// <summary>Google ya verificó el correo: la cuenta empieza en el paso del segundo factor.</summary>
    public static Usuario ConGoogle(string correo, string nombre, string sujeto, string terminosVersion, TimeProvider reloj)
    {
        var usuario = new Usuario(correo, nombre, null, sujeto, "es", Tema.Sistema, PlanUsuario.Gratuito,
            EstadoUsuario.PendienteMfa, terminosVersion, reloj);
        usuario.VerificadoEn = usuario.RegistradoEn;
        return usuario;
    }

    /// <summary>Entrega un registro sin verificar a quien demuestra con Google que el correo es suyo. La contraseña,
    /// que pudo elegir otra persona, se descarta.</summary>
    public void TomarConGoogle(string nombre, string sujeto, string terminosVersion, TimeProvider reloj)
    {
        ExigirPendiente();
        SujetoGoogle = Validacion.Texto(sujeto, 255);
        Nombre = Validacion.Texto(nombre, 120);
        TerminosVersion = Validacion.Texto(terminosVersion, 24);
        HashContrasena = null;
        AceptoTerminosEn = reloj.GetUtcNow();
        VerificadoEn = AceptoTerminosEn;
        Estado = EstadoUsuario.PendienteMfa;
    }

    public void CambiarContrasena(string hash)
    {
        if (HashContrasena is null || Estado is not (EstadoUsuario.Activo or EstadoUsuario.PendienteMfa))
            throw new InvalidOperationException("Se requiere una cuenta verificada con contraseña.");
        HashContrasena = Validacion.Texto(hash, 255);
    }

    /// <summary>Se llama al completar todos los pasos, no al acertar solo la contraseña.</summary>
    public void RegistrarAcceso() => IntentosFallidos = 0;

    public void Desbloquear()
    {
        BloqueadoEn = null;
        IntentosFallidos = 0;
    }

    private void ExigirPendiente()
    {
        if (Estado != EstadoUsuario.PendienteCorreo || SujetoGoogle is not null)
            throw new InvalidOperationException("Se requiere un registro local pendiente de verificar.");
    }

    public Guid Id { get; private set; }
    public string Correo { get; private set; } = null!;
    public string Nombre { get; private set; } = null!;
    public string Idioma { get; private set; } = null!;
    public string TerminosVersion { get; private set; } = null!;
    public string? HashContrasena { get; private set; }
    public string? SujetoGoogle { get; private set; }
    public string? FotoRef { get; private set; }
    public Tema Tema { get; private set; }
    public PlanUsuario Plan { get; private set; }
    public EstadoUsuario Estado { get; private set; }
    public DateTimeOffset RegistradoEn { get; private set; }
    public DateTimeOffset AceptoTerminosEn { get; private set; }
    public DateTimeOffset? VerificadoEn { get; private set; }
    public DateTimeOffset? BloqueadoEn { get; private set; }
    public int IntentosFallidos { get; private set; }
}
