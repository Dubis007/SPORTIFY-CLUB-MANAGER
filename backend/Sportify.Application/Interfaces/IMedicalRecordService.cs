using Sportify.Application.DTOs.MedicalRecords;

namespace Sportify.Application.Interfaces;

public interface IMedicalRecordService
{
    Task<MedicalRecordDto?> GetByUserIdAsync(int targetUserId, int requesterUserId, string requesterRole);
    Task<MedicalRecordDto> UpsertAsync(int targetUserId, SaveMedicalRecordDto dto, int requesterUserId, string requesterRole);
}
