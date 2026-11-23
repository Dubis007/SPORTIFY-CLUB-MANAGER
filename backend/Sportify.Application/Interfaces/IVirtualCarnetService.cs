using Microsoft.AspNetCore.Http;
using Sportify.Application.DTOs.Carnet;

namespace Sportify.Application.Interfaces;

public interface IVirtualCarnetService
{
    Task<VirtualCarnetDto?> GetCarnetByUserIdAsync(int targetUserId, int requesterUserId, string requesterRole);
    Task<PublicCarnetVerificationDto?> VerifyByQrTokenAsync(string qrToken);
    Task<VirtualCarnetDto> UploadCarnetPhotoAsync(int targetUserId, IFormFile file, int requesterUserId, string requesterRole);
    Task<(byte[] Content, string ContentType, string FileName)?> GetPhotoByQrTokenAsync(string qrToken);
}
