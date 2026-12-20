namespace FinGenius.Domain;

public sealed record Partida(Guid CategoriaId, decimal Monto);

public sealed record DatosTransaccion(Guid CuentaId, string Tipo, decimal Monto, DateOnly Fecha,
    string? Descripcion = null, string? Comercio = null, Guid? CategoriaId = null,
    Guid[]? EtiquetaIds = null, Partida[]? Partes = null)
{
    public string? Error(TimeProvider reloj)
    {
        if (CuentaId == Guid.Empty || CategoriaId == Guid.Empty)
            return "Revisa la cuenta y la categoría.";
        if (!Categoria.TipoValido(Tipo))
            return "El tipo debe ser ingreso o gasto.";
        if (!ImporteValido(Monto))
            return "El monto debe ser positivo y admitir hasta 15 enteros y 4 decimales.";
        var hoy = DateOnly.FromDateTime(reloj.GetUtcNow().ToOffset(TimeSpan.FromHours(-4)).DateTime);
        if (Fecha == default || Fecha > hoy)
            return "La fecha es obligatoria y no puede ser futura en Santo Domingo.";
        if (Descripcion is { Length: > 255 } || Comercio is { Length: > 150 } ||
            Descripcion?.Contains('\0') == true || Comercio?.Contains('\0') == true)
            return "Revisa la descripción y el comercio.";
        if (EtiquetaIds is { } ids && (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length))
            return "Las etiquetas deben ser válidas y no repetirse.";
        if (Partes is { Length: > 0 })
        {
            if (Partes.Any(p => p is null || p.CategoriaId == Guid.Empty || !ImporteValido(p.Monto)) ||
                Partes.Sum(p => p.Monto) != Monto)
                return "Cada partida debe tener categoría y monto positivo. La suma debe coincidir con el total.";
        }
        return null;
    }

    private static bool ImporteValido(decimal valor) =>
        valor is > 0 and < 1000000000000000m && decimal.Round(valor, 4) == valor;
}

public sealed class Transaccion
{
    private Transaccion() { }

    public Transaccion(DatosTransaccion datos, Guid? duplicadoDeId, TimeProvider reloj) =>
        Editar(datos, duplicadoDeId, reloj);

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CuentaId { get; private set; }
    public Guid? CategoriaId { get; private set; }
    public decimal Monto { get; private set; }
    public DateOnly Fecha { get; private set; }
    public string Tipo { get; private set; } = null!;
    public string Origen { get; private set; } = "manual";
    public string Estado { get; private set; } = "por_revisar";
    public string? Descripcion { get; private set; }
    public string? Comercio { get; private set; }
    public Guid? DuplicadoDeId { get; private set; }
    public DateTimeOffset? ConfirmadaEn { get; private set; }
    public string? MotivoAnulacion { get; private set; }

    private readonly List<ParteTransaccion> _partes = [];
    private readonly List<TransaccionEtiqueta> _etiquetas = [];
    public IReadOnlyCollection<ParteTransaccion> Partes => _partes;
    public IReadOnlyCollection<TransaccionEtiqueta> Etiquetas => _etiquetas;

    public void Editar(DatosTransaccion datos, Guid? duplicadoDeId, TimeProvider reloj)
    {
        if (Estado == "anulada")
            throw new InvalidOperationException("La transacción está anulada.");
        if (datos.Error(reloj) is { } error)
            throw new ArgumentException(error, nameof(datos));
        var revisar = CuentaId != datos.CuentaId || Fecha != datos.Fecha || Monto != datos.Monto;
        CuentaId = datos.CuentaId;
        Tipo = datos.Tipo;
        Monto = datos.Monto;
        Fecha = datos.Fecha;
        Descripcion = datos.Descripcion?.Trim();
        Comercio = datos.Comercio?.Trim();
        CategoriaId = datos.CategoriaId;

        if (revisar)
        {
            DuplicadoDeId = duplicadoDeId;
            Estado = duplicadoDeId.HasValue ? "por_revisar" : "confirmada";
            ConfirmadaEn = duplicadoDeId.HasValue ? null : reloj.GetUtcNow();
        }

        var ids = (datos.EtiquetaIds ?? []).ToHashSet();
        foreach (var enlace in _etiquetas)
            enlace.Activar(ids.Remove(enlace.EtiquetaId));
        foreach (var id in ids)
            _etiquetas.Add(new TransaccionEtiqueta(Id, id));

        var nuevas = (datos.Partes ?? []).ToList();
        foreach (var parte in _partes.Where(p => p.Activa))
            if (!nuevas.Remove(new Partida(parte.CategoriaId, parte.Monto)))
                parte.Anular();
        foreach (var parte in nuevas)
            _partes.Add(new ParteTransaccion(Id, parte));
    }

    public void Confirmar(TimeProvider reloj)
    {
        if (Estado == "anulada")
            throw new InvalidOperationException("La transacción está anulada.");
        Estado = "confirmada";
        ConfirmadaEn ??= reloj.GetUtcNow();
    }

    public void Anular(string motivo)
    {
        if (Estado == "anulada")
            return;
        MotivoAnulacion = Validacion.Texto(motivo.Trim(), 500);
        Estado = "anulada";
    }

    public void Reasignar(Guid anterior, Guid destino)
    {
        if (Estado == "anulada")
            return;
        if (CategoriaId == anterior)
            CategoriaId = destino;
        foreach (var parte in _partes.Where(p => p.Activa && p.CategoriaId == anterior))
            parte.Reasignar(destino);
    }
}

public sealed class ParteTransaccion
{
    private ParteTransaccion() { }

    internal ParteTransaccion(Guid transaccionId, Partida partida)
    {
        TransaccionId = transaccionId;
        CategoriaId = partida.CategoriaId;
        Monto = partida.Monto;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid TransaccionId { get; private set; }
    public Guid CategoriaId { get; private set; }
    public decimal Monto { get; private set; }
    public bool Activa { get; private set; } = true;
    internal void Anular() => Activa = false;
    internal void Reasignar(Guid destino) => CategoriaId = destino;
}

public sealed class TransaccionEtiqueta
{
    private TransaccionEtiqueta() { }

    internal TransaccionEtiqueta(Guid transaccionId, Guid etiquetaId)
    {
        TransaccionId = transaccionId;
        EtiquetaId = etiquetaId;
    }

    public Guid TransaccionId { get; private set; }
    public Guid EtiquetaId { get; private set; }
    public bool Activa { get; private set; } = true;
    internal void Activar(bool activa) => Activa = activa;
}
