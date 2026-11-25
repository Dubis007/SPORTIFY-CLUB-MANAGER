using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

/// <summary>
/// Movimiento del saldo a favor de un deportista. El saldo es la suma de lo generado menos lo aplicado: no se guarda
/// aparte, así que no puede quedar distinto de sus movimientos.
/// </summary>
public class MovimientoSaldoFavor
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }

    /// <summary>Membresía de la que sobró el dinero, o a la que se aplicó.</summary>
    public int? MembresiaId { get; set; }

    /// <summary>Pago del que sobró; null si sobró de abonos o si el movimiento aplica el saldo.</summary>
    public int? PagoId { get; set; }
    public TipoMovimientoSaldo Tipo { get; set; }

    /// <summary>Siempre positivo: el signo lo da <see cref="Tipo"/>.</summary>
    public decimal MontoCOP { get; set; }
    public string Detalle { get; set; } = string.Empty;

    /// <summary>Quien aprobó el pago o aplicó el saldo.</summary>
    public int? RegistradoPorId { get; set; }
    public DateTime Fecha { get; set; } = ColombiaClock.Now;

    public virtual Usuario Usuario { get; set; } = null!;
    public virtual Membresia? Membresia { get; set; }
    public virtual Pago? Pago { get; set; }

    /// <summary>Lo que este movimiento suma o resta al saldo.</summary>
    public decimal MontoConSigno => Tipo == TipoMovimientoSaldo.GENERADO ? MontoCOP : -MontoCOP;
}
