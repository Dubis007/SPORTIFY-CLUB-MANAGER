namespace Sportify.Application.DTOs.Payments;

/// <summary>Saldo a favor de un deportista y la cuota a la que se puede aplicar.</summary>
public class MemberCreditDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public decimal SaldoFavorCOP { get; set; }

    /// <summary>Lo que se aplicaría ahora a su cuota más antigua: el saldo o lo que falta de ella, lo que sea menor.</summary>
    public decimal AplicableCOP { get; set; }
    public string? Plan { get; set; }
    public DateTime? PeriodoDesde { get; set; }
    public DateTime? PeriodoHasta { get; set; }
    public decimal SaldoCuotaCOP { get; set; }
    public List<MemberCreditMovementDto> Movimientos { get; set; } = [];
}

public class MemberCreditMovementDto
{
    public int Id { get; set; }

    /// <summary>GENERADO (entró) o APLICADO (se usó en una cuota).</summary>
    public string Tipo { get; set; } = string.Empty;
    public decimal MontoCOP { get; set; }
    public string Detalle { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
}
