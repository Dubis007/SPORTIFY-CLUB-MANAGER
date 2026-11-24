using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Sportify.Application.DTOs.Common;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR")]
    [ProducesResponseType(typeof(PagedResult<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationParams pagination)
    {
        var payments = await _paymentService.GetPagedAsync(pagination);
        return Ok(payments);
    }

    [HttpGet("summary")]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR")]
    [ProducesResponseType(typeof(PaymentSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary()
    {
        var summary = await _paymentService.GetSummaryAsync();
        return Ok(summary);
    }

    [HttpGet("options")]
    [Authorize(Roles = "CONTADOR,ADMIN,Admin")]
    public async Task<IActionResult> GetOptions()
    {
        var options = await _paymentService.GetOptionsAsync();
        return Ok(options);
    }

    /// <summary>
    /// Consulta la Cartera en Mora (Deudas acumulables sin recargos y bandera AutorizadoEntrenarEnMora).
    /// Visible para ADMIN, CONTADOR y el propio MIEMBRO.
    /// </summary>
    [HttpGet("overdue-portfolio")]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR,MIEMBRO")]
    public async Task<IActionResult> GetOverduePortfolio([FromQuery] int? usuarioId = null)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                       ?? User.FindFirst("sub")?.Value;
        int.TryParse(userIdClaim, out var currentUserId);

        var isStaff = User.IsInRole("ADMIN") || User.IsInRole("Admin") || User.IsInRole("CONTADOR");
        var effectiveUserId = isStaff ? usuarioId : currentUserId;

        var portfolio = await _paymentService.GetOverduePortfolioAsync(effectiveUserId);
        return Ok(portfolio);
    }

    /// <summary>
    /// Autoriza o revoca que un deportista en mora pueda seguir entrenando (y mantenga activo su Carnet QR).
    /// Exclusivo de ADMIN y CONTADOR.
    /// </summary>
    [HttpPatch("overdue-portfolio/{usuarioId:int}/authorize-training")]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR")]
    public async Task<IActionResult> AuthorizeOverdueTraining(
        int usuarioId,
        [FromBody] AuthorizeOverdueTrainingDto dto)
    {
        var updated = await _paymentService.SetOverdueTrainingAuthorizationAsync(usuarioId, dto.AutorizadoEntrenarEnMora);
        return Ok(updated);
    }

    [HttpPost]
    [Authorize(Roles = "MIEMBRO")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreatePaymentDto dto)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                       ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        var payment = await _paymentService.CreateAsync(userId, dto);
        return CreatedAtAction(nameof(GetAll), payment);
    }

    [HttpPost("manual")]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR")]
    public async Task<IActionResult> ManualRegister([FromBody] ManualPaymentDto dto)
    {
        var aprobadorIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                            ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(aprobadorIdClaim, out var aprobadorId))
            return Unauthorized();

        var pago = await _paymentService.ManualRegisterAsync(aprobadorId, dto);
        return Ok(pago);
    }

    [HttpPost("manual-with-receipt")]
    [Authorize(Roles = "MIEMBRO,CONTADOR,ADMIN,Admin")]
    public async Task<IActionResult> ManualWithReceipt([FromForm] ManualPaymentWithReceiptDto dto)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                       ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(userIdClaim, out var currentUserId))
            return Unauthorized();

        var isStaff = User.IsInRole("ADMIN") || User.IsInRole("Admin") || User.IsInRole("CONTADOR");
        if (!isStaff)
        {
            // El deportista solo registra pagos a su nombre: el titular sale de la sesión, no del formulario
            dto.UsuarioId = currentUserId;
        }
        else if (dto.UsuarioId <= 0)
        {
            // El personal registra pagos de otros: debe indicar a quién (misma respuesta que la validación del modelo)
            ModelState.AddModelError(nameof(dto.UsuarioId), "El identificador de usuario no es válido");
            return ValidationProblem(statusCode: StatusCodes.Status400BadRequest, modelStateDictionary: ModelState);
        }

        try
        {
            var result = await _paymentService.ManualWithReceiptAsync(dto);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Forbid(ex.Message);
        }
    }

    [HttpPatch("{id:int}/approve")]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Approve(int id)
    {
        var aprobadorIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                            ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(aprobadorIdClaim, out var aprobadorId))
            return Unauthorized();

        var payment = await _paymentService.ApproveAsync(id, aprobadorId);
        return Ok(payment);
    }

    [HttpPatch("{id:int}/reject")]
    [Authorize(Roles = "ADMIN,Admin,CONTADOR")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reject(int id, [FromBody] RejectPaymentDto dto)
    {
        var aprobadorIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                            ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(aprobadorIdClaim, out var aprobadorId))
            return Unauthorized();

        var payment = await _paymentService.RejectAsync(id, aprobadorId, dto);
        return Ok(payment);
    }
}
