using System.ComponentModel.DataAnnotations;
using Sportify.Application.DTOs.Common;
using Sportify.Domain.Enums;

namespace Sportify.Application.DTOs.Payments;

/// <summary>Filtros del listado de pagos (HU-CONT-01). Se aplican a todas las páginas, no a la que está a la vista.</summary>
public class PaymentFilterDto : PaginationParams
{
    [EnumDataType(typeof(EstadoPago))]
    public EstadoPago? Estado { get; set; }

    /// <summary>Nombre o documento del deportista, o el número del pago.</summary>
    [MaxLength(100)]
    public string? Buscar { get; set; }

    public DateOnly? Desde { get; set; }

    public DateOnly? Hasta { get; set; }
}
