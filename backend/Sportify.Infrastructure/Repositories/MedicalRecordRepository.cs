using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class MedicalRecordRepository : IMedicalRecordRepository
{
    private readonly SportifyDbContext _context;

    public MedicalRecordRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<FichaMedica?> GetByUsuarioIdAsync(int usuarioId)
    {
        return await _context.FichasMedicas
            .Include(f => f.Usuario)
            .Include(f => f.Acudientes)
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.UsuarioId == usuarioId);
    }

    public async Task<FichaMedica> UpsertAsync(FichaMedica fichaMedica)
    {
        var existing = await _context.FichasMedicas
            .Include(f => f.Acudientes)
            .FirstOrDefaultAsync(f => f.UsuarioId == fichaMedica.UsuarioId);

        if (existing is null)
        {
            fichaMedica.CreadoEn = ColombiaClock.Now;
            fichaMedica.ActualizadoEn = ColombiaClock.Now;
            _context.FichasMedicas.Add(fichaMedica);
            await _context.SaveChangesAsync();
            return fichaMedica;
        }

        existing.Apellidos = fichaMedica.Apellidos;
        existing.TipoDocumento = fichaMedica.TipoDocumento;
        existing.Identificacion = fichaMedica.Identificacion;
        existing.TipoSangre = fichaMedica.TipoSangre;
        existing.Eps = fichaMedica.Eps;
        existing.PolizaSeguro = fichaMedica.PolizaSeguro;
        existing.ActualizadoEn = ColombiaClock.Now;

        _context.Acudientes.RemoveRange(existing.Acudientes);
        existing.Acudientes.Clear();

        foreach (var acudiente in fichaMedica.Acudientes)
        {
            acudiente.FichaMedicaId = existing.Id;
            existing.Acudientes.Add(acudiente);
        }

        await _context.SaveChangesAsync();
        return existing;
    }
}
