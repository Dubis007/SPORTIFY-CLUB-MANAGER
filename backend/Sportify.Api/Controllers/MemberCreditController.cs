using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

/// <summary>Saldo a favor de los deportistas. El MIEMBRO consulta el suyo; ADMIN y CONTADOR lo consultan y lo aplican.</summary>
[ApiController]
[Route("api/payments/credit")]
[Authorize(Roles = "SUPERADMIN,ADMIN,Admin,CONTADOR,MIEMBRO")]
public class MemberCreditController : ControllerBase
{
    private readonly IMemberCreditService _creditService;

    public MemberCreditController(IMemberCreditService creditService)
    {
        _creditService = creditService;
    }

    /// <summary>Saldo a favor, sus movimientos y la cuota a la que se puede aplicar.</summary>
    [HttpGet("{usuarioId:int}")]
    [ProducesResponseType(typeof(MemberCreditDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(int usuarioId)
    {
        if (CurrentUserId is not int currentUserId)
            return this.UnauthorizedProblem();

        var isStaff = User.IsInRole("SUPERADMIN") || User.IsInRole("ADMIN") || User.IsInRole("Admin") || User.IsInRole("CONTADOR");
        if (!isStaff && usuarioId != currentUserId)
            throw new ForbiddenAccessException("Solo puedes consultar tu propio saldo a favor.");

        return Ok(await _creditService.GetAsync(usuarioId));
    }

    /// <summary>Aplica el saldo a favor a la cuota más antigua sin pagar, hasta lo que falte de ella.</summary>
    [HttpPost("{usuarioId:int}/apply")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,CONTADOR")]
    [ProducesResponseType(typeof(MemberCreditDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Apply(int usuarioId)
    {
        if (CurrentUserId is not int currentUserId)
            return this.UnauthorizedProblem();

        return Ok(await _creditService.ApplyAsync(usuarioId, currentUserId));
    }

    private int? CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) ? id : null;
}
