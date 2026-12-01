using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/locations")]
[Authorize(Roles = "ADMIN,Admin")]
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
        if (result == null) return NotFound();
        return Ok(result);
    }

    /// <summary>Activa o desactiva una sede. ESCUELA y CLUB siempre están habilitadas.</summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(int id, [FromBody] bool activo)
    {
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = activo ? "ACTIVATE" : "DEACTIVATE";
        if (!await _locationService.SetStatusAsync(id, activo)) return NotFound();
        return NoContent();
    }

    /// <summary>Elimina una sede sin usuarios ni entrenamientos. ESCUELA y CLUB no se eliminan.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _locationService.DeleteAsync(id)) return NotFound();
        return NoContent();
    }
}
