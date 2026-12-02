using Sportify.Application.DTOs.Trainings;
using Sportify.Domain.Enums;

namespace Sportify.Application.Interfaces;

public interface ITrainingService
{
    Task<IEnumerable<TrainingDto>> GetAllAsync(
        int? requesterUserId = null,
        string? requesterRole = null,
        int? year = null,
        int? month = null,
        string? categoria = null,
        bool onlyUpcoming = false);

    Task<TrainingFormOptionsDto> GetFormOptionsAsync(int? actingCoachId = null);
    Task<TrainingDto> CreateAsync(SaveTrainingDto dto, int? actingCoachId = null);
    Task<TrainingDto?> UpdateAsync(int id, SaveTrainingDto dto, int? actingCoachId = null);
    Task<bool> DeleteAsync(int id);
    Task<TrainingDto?> CloseTrainingAsync(int id);

    Task<IEnumerable<TrainingAttendanceMemberDto>> GetAttendanceAsync(
        int id,
        string? categoriasFiltro = null,
        int? edadFiltro = null);

    Task<byte[]?> GenerateAttendanceSheetPdfAsync(
        int id,
        string? categoriasFiltro = null,
        int? edadFiltro = null);

    Task<IEnumerable<MemberMonthlyAttendanceSummaryDto>> SearchMonthlyAttendanceAsync(
        int year,
        int month,
        string? search = null,
        string? categoria = null,
        int? usuarioId = null);

    Task<(bool IsSuccess, string ErrorMessage)> MarkAttendanceAsync(
        int id,
        int usuarioId,
        EstadoAsistencia estado,
        string? observaciones);
}
