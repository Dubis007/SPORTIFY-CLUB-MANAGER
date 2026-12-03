using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Domain.Rules;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>Lista usuarios del sistema con filtros opcionales por modalidad (ESCUELA/CLUB), categoría y edad exacta.</summary>
    [HttpGet]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,CONTADOR,ENTRENADOR")]
    [ProducesResponseType(typeof(IEnumerable<UserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? modalidad = null,
        [FromQuery] string? categoria = null,
        [FromQuery] int? edad = null)
    {
        // El ADMIN (y SUPERADMIN en soporte) ve a todos; ENTRENADOR y CONTADOR solo trabajan con deportistas
        var soloMiembros = !(User.IsInRole("SUPERADMIN") || User.IsInRole("ADMIN") || User.IsInRole("Admin"));
        var users = await _userService.GetAllAsync(modalidad, categoria, edad, soloMiembros);
        return Ok(users);
    }

    /// <summary>Devuelve el catálogo oficial de modalidades (ESCUELA, CLUB), categorías por edad y documentos permitidos (CC, TI).</summary>
    [HttpGet("catalogs")]
    [Authorize]
    public IActionResult GetCatalogs()
    {
        return Ok(new
        {
            DocumentTypes = SportifyCategoryRules.AllowedDocumentTypes,
            Modalities = new[]
            {
                new { Id = SportifyCategoryRules.EscuelaSedeId, Nombre = SportifyCategoryRules.ModalidadEscuela, Categorias = SportifyCategoryRules.EscuelaCategories },
                new { Id = SportifyCategoryRules.ClubSedeId, Nombre = SportifyCategoryRules.ModalidadClub, Categorias = SportifyCategoryRules.ClubCategories }
            },
            ClubAgeRules = new[]
            {
                new { Categoria = "PRECLUB", RangoEdad = "Menores de 7 años", Edades = new[] { 4, 5, 6 } },
                new { Categoria = "MENORES", RangoEdad = "7 a 10 años", Edades = new[] { 7, 8, 9, 10 } },
                new { Categoria = "TRANSICION", RangoEdad = "11 a 13 años", Edades = new[] { 11, 12, 13 } },
                new { Categoria = "PREJUVENIL", RangoEdad = "14 años", Edades = new[] { 14 } },
                new { Categoria = "JUVENIL", RangoEdad = "15 a 17 años", Edades = new[] { 15, 16, 17 } },
                new { Categoria = "MAYORES", RangoEdad = "18 años en adelante (Única / Senior)", Edades = Array.Empty<int>() }
            }
        });
    }

    /// <summary>Lista los próximos cumpleaños de los integrantes activos del club para avisos en calendario y Toast.</summary>
    [HttpGet("birthdays")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,ENTRENADOR,MIEMBRO,CONTADOR")]
    [ProducesResponseType(typeof(IEnumerable<UpcomingBirthdayDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUpcomingBirthdays([FromQuery] int withinDays = 366)
    {
        var birthdays = await _userService.GetUpcomingBirthdaysAsync(withinDays);
        return Ok(birthdays);
    }

    /// <summary>Obtiene un usuario por ID.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user is null) return this.NotFoundProblem($"Usuario con ID {id} no encontrado.");
        return Ok(user);
    }

    /// <summary>Crea un nuevo usuario.</summary>
    [HttpPost]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateUserDto dto)
    {
        var user = await _userService.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    /// <summary>Actualiza los datos de un usuario.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserDto dto)
    {
        var user = await _userService.UpdateAsync(id, dto);
        return Ok(user);
    }

    /// <summary>Promueve un deportista de ESCUELA a CLUB (ejecutable por ADMIN y ENTRENADOR).</summary>
    [HttpPost("{id:int}/promote-to-club")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PromoteToClub(int id, [FromBody] PromoteToClubDto? dto = null)
    {
        var user = await _userService.PromoteToClubAsync(id, dto?.CategoriaClub);
        return Ok(user);
    }

    /// <summary>Cambia la categoría deportiva de un miembro (ejecutable por ADMIN y ENTRENADOR, ej. menor sobresaliente a Transición).</summary>
    [HttpPatch("{id:int}/category")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AssignCategory(int id, [FromBody] AssignCategoryDto dto)
    {
        var user = await _userService.AssignCategoryAsync(id, dto);
        return Ok(user);
    }

    /// <summary>Elimina un usuario del sistema (Hard Delete exclusivo de ADMIN).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        await _userService.DeleteAsync(id);
        return NoContent();
    }

    /// <summary>Activa o desactiva un usuario (borrado lógico).</summary>
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(int id, [FromBody] bool activo)
    {
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = activo ? "ACTIVATE" : "DEACTIVATE";
        await _userService.SetStatusAsync(id, activo);
        return NoContent();
    }

    /// <summary>Resetea la contraseña de un usuario por defecto y apaga la alarma.</summary>
    [HttpPost("{id:int}/reset-password")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(int id)
    {
        await _userService.ResetPasswordAsync(id, "Sportify2026!");
        return NoContent();
    }
}
