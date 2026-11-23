using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IMedicalRecordRepository
{
    Task<FichaMedica?> GetByUsuarioIdAsync(int usuarioId);
    Task<FichaMedica> UpsertAsync(FichaMedica fichaMedica);
}
