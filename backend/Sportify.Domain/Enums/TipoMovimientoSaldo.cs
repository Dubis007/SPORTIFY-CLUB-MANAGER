namespace Sportify.Domain.Enums;

public enum TipoMovimientoSaldo
{
    /// <summary>Entró al saldo a favor: sobró de un pago o de un abono.</summary>
    GENERADO,

    /// <summary>Salió del saldo a favor: se usó para cubrir una cuota.</summary>
    APLICADO
}
