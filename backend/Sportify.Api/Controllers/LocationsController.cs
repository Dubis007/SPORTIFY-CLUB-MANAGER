using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/locations")]
[Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
public class LocationsController : ControllerBase
{
    private readonly ILocationService _locationService;

    public LocationsController(ILocationService locationService)
    {
        _locationService = locationService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var locations = await _locationService.GetAllAsync();
        return Ok(locations);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveLocationDto dto)
    {
        var result = await _locationService.CreateAsync(dto);
        return Ok(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] SaveLocationDto dto)
    {
        var result = await _locationService.UpdateAsync(id, dto);
        if (result == null) return this.NotFoundProblem("Sede no encontrada.");
        if (!result.Activo && result.DeportistasTrasladados.HasValue && result.SedeDestinoId.HasValue)
        {
            HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = "DEACTIVATE";
            HttpContext.Items[GlobalAuditMiddleware.DetailItemKey] =
                $"Desactivación de sede {result.Nombre} (#{result.Id}): {result.DeportistasTrasladados.Value} deportista(s) trasladado(s) a {result.SedeDestinoNombre} (#{result.SedeDestinoId.Value}).";
        }
        return Ok(result);
    }

    /// <summary>
    /// Activa o desactiva una sede. En ESCUELA y CLUB la desactivación traslada a todos sus deportistas a la otra sede
    /// oficial activa; nunca pueden quedar ambas inactivas. Al reactivar no se devuelven automáticamente.
    /// </summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(LocationStatusResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(int id, [FromBody] bool activo)
    {
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = activo ? "ACTIVATE" : "DEACTIVATE";
        var result = await _locationService.SetStatusAsync(id, activo);
        if (result is null) return this.NotFoundProblem("Sede no encontrada.");

        if (!activo && result.SedeDestinoId.HasValue)
        {
            HttpContext.Items[GlobalAuditMiddleware.DetailItemKey] =
                $"Desactivación de sede {result.Nombre} (#{result.Id}): {result.DeportistasTrasladados} deportista(s) trasladado(s) a {result.SedeDestinoNombre} (#{result.SedeDestinoId.Value}).";
        }
        else if (activo && result.Id is 1 or 2)
        {
            HttpContext.Items[GlobalAuditMiddleware.DetailItemKey] =
                $"Reactivación de sede {result.Nombre} (#{result.Id}). Los deportistas no se devuelven automáticamente.";
        }

        return Ok(result);
    }

    /// <summary>Elimina una sede sin usuarios ni entrenamientos. ESCUELA y CLUB no se eliminan.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _locationService.DeleteAsync(id)) return this.NotFoundProblem("Sede no encontrada.");
        return NoContent();
    }
}
