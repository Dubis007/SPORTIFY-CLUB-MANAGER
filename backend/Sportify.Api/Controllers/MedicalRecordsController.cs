using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.MedicalRecords;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

/// <summary>
/// Controlador de Fichas Médicas y Acudientes.
/// Visibilidad estricta: ADMIN, ENTRENADOR (solo lectura) y el propio MIEMBRO. Bloqueado para CONTADOR y terceros.
/// </summary>
[ApiController]
[Route("api/medical-records")]
[Authorize]
public class MedicalRecordsController : ControllerBase
{
    private readonly IMedicalRecordService _medicalRecordService;

    public MedicalRecordsController(IMedicalRecordService medicalRecordService)
    {
        _medicalRecordService = medicalRecordService;
    }

    private (int UserId, string Role) GetRequesterContext()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!int.TryParse(userIdStr, out var userId))
            throw new UnauthorizedAccessException("Usuario no autenticado.");

        var role = User.FindFirstValue(ClaimTypes.Role)
                ?? User.FindFirstValue("role")
                ?? "MIEMBRO";

        return (userId, role);
    }

    /// <summary>Obtiene la ficha médica del deportista autenticado.</summary>
    [HttpGet("me")]
    [Authorize(Roles = "SUPERADMIN,MIEMBRO,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> GetMyMedicalRecord()
    {
        var (userId, role) = GetRequesterContext();
        var record = await _medicalRecordService.GetByUserIdAsync(userId, userId, role);
        if (record is null) return this.NotFoundProblem("Aún no se ha registrado la ficha médica.");
        return Ok(record);
    }

    /// <summary>Obtiene la ficha médica de un miembro por ID (Permitido solo a ADMIN, ENTRENADOR y el propio MIEMBRO).</summary>
    [HttpGet("{usuarioId:int}")]
    public async Task<IActionResult> GetByUserId(int usuarioId)
    {
        var (requesterId, role) = GetRequesterContext();
        try
        {
            var record = await _medicalRecordService.GetByUserIdAsync(usuarioId, requesterId, role);
            if (record is null) return this.NotFoundProblem("El miembro no posee ficha médica registrada.");
            return Ok(record);
        }
        catch (UnauthorizedAccessException ex)
        {
            return this.ForbiddenProblem(ex.Message);
        }
    }

    /// <summary>Crea o actualiza la ficha médica del propio miembro autenticado.</summary>
    [HttpPut("me")]
    [Authorize(Roles = "SUPERADMIN,MIEMBRO,ADMIN,Admin")]
    public async Task<IActionResult> UpsertMyMedicalRecord([FromBody] SaveMedicalRecordDto dto)
    {
        var (userId, role) = GetRequesterContext();
        var saved = await _medicalRecordService.UpsertAsync(userId, dto, userId, role);
        return Ok(saved);
    }

    /// <summary>Crea o actualiza la ficha médica de un miembro (Exclusivo de ADMIN y el propio MIEMBRO; bloqueado para ENTRENADOR y CONTADOR).</summary>
    [HttpPut("{usuarioId:int}")]
    public async Task<IActionResult> UpsertByUserId(int usuarioId, [FromBody] SaveMedicalRecordDto dto)
    {
        var (requesterId, role) = GetRequesterContext();
        try
        {
            var saved = await _medicalRecordService.UpsertAsync(usuarioId, dto, requesterId, role);
            return Ok(saved);
        }
        catch (UnauthorizedAccessException ex)
        {
            return this.ForbiddenProblem(ex.Message);
        }
    }
}
