using Sportify.Application.DTOs.Users;

namespace Sportify.Application.Interfaces;

/// <summary>Interfaz del servicio CRUD de usuarios, modalidades (ESCUELA/CLUB), categorías y promoción.</summary>
public interface IUserService
{
    /// <param name="soloMiembros">true para devolver solo deportistas (rol MIEMBRO), sin el personal del club.</param>
    Task<IEnumerable<UserDto>> GetAllAsync(string? modalidad = null, string? categoria = null, int? edad = null, bool soloMiembros = false);
    Task<UserDto?> GetByIdAsync(int id);
    Task<UserDto> CreateAsync(CreateUserDto dto);
    Task<UserDto> UpdateAsync(int id, UpdateUserDto dto);
    Task<UserDto> PromoteToClubAsync(int id, string? categoriaClub = null);
    Task<UserDto> AssignCategoryAsync(int id, AssignCategoryDto dto);
    Task DeleteAsync(int id);
    Task SetStatusAsync(int id, bool activo);
    Task ResetPasswordAsync(int id, string defaultPassword);
    Task<IEnumerable<UpcomingBirthdayDto>> GetUpcomingBirthdaysAsync(int withinDays = 366, DateTime? referenceDate = null);
}
