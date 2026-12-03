using Sportify.Application.DTOs.Alerts;
using Sportify.Application.Interfaces;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class AlertsService : IAlertsService
{
    private const int DiasAntesDeLaFechaLimite = 7;

    private readonly IUserService _userService;
    private readonly IPaymentService _paymentService;

    public AlertsService(IUserService userService, IPaymentService paymentService)
    {
        _userService = userService;
        _paymentService = paymentService;
    }

    public async Task<AlertsPanelResponseDto> GetAlertsPanelAsync(
        int requesterUserId,
        string requesterRole,
        DateTime? referenceColombiaDate = null)
    {
        var nowColombia = referenceColombiaDate ?? ColombiaClock.Now;
        var today = nowColombia.Date;
        var role = (requesterRole ?? "MIEMBRO").Trim().ToUpperInvariant();
        if (role == "SUPERADMIN" && referenceColombiaDate is null)
        {
            // En la consola global sin club seleccionado o en soporte, nunca emite alerta de documento provisional
        }
        var isFinancialStaff = role is "ADMIN" or "CONTADOR" or "SUPERADMIN";

        var panel = new AlertsPanelResponseDto
        {
            RolSolicitante = role,
            FechaHoraColombia = nowColombia,
            EnVentanaPagoPrimeros15Dias = ColombiaClock.IsWithinMonthlyPaymentWindow(today),
            EnVentanaAlertaTemprana8Al15 = ColombiaClock.IsWithinEarlyPaymentAlertWindow(today)
        };

        // 1. Verificar documento provisional pendiente solo para MIEMBRO y ENTRENADOR (nunca ADMIN ni CONTADOR)
        if (role is "MIEMBRO" or "ENTRENADOR")
        {
            var currentUser = await _userService.GetByIdAsync(requesterUserId);
            if (currentUser is not null && currentUser.RequiereActualizarDocumento)
            {
                panel.RequiereActualizarDocumentoPropio = true;
                panel.ToastsInmediatos.Add(new AlertNotificationItemDto
                {
                    Tipo = "ACTUALIZAR_DOCUMENTO_PROVISIONAL",
                    Severidad = "WARNING",
                    UsuarioId = currentUser.Id,
                    NombreUsuario = $"{currentUser.Nombre} {currentUser.Apellido}".Trim(),
                    Titulo = "Actualización de Documento Obligatoria",
                    Mensaje = $"Tu cuenta registra un documento provisional ({currentUser.NumeroDocumento}). Por favor actualízalo a tu CC o TI definitiva.",
                    EsToastDirecto = true
                });
            }
        }

        // 2. Cumpleaños: Toast directo el día del cumpleaños + aviso en calendario 1 semana (7 días) antes
        var upcomingBirthdays7Days = (await _userService.GetUpcomingBirthdaysAsync(withinDays: 7, referenceDate: today)).ToList();
        panel.AlertasCumpleanosCalendario7Dias = upcomingBirthdays7Days;

        foreach (var b in upcomingBirthdays7Days.Where(b => b.EsHoy))
        {
            panel.ToastsInmediatos.Add(new AlertNotificationItemDto
            {
                Tipo = "CUMPLEANOS_HOY_TOAST",
                Severidad = "CELEBRATION",
                UsuarioId = b.UsuarioId,
                NombreUsuario = b.NombreCompleto,
                Titulo = "¡Feliz Cumpleaños en Sportify!",
                Mensaje = $"Hoy ({b.Dia:D2}/{b.Mes:D2}) está cumpliendo años {b.NombreCompleto} ({b.Rol}).",
                DiasRestantes = 0,
                EsToastDirecto = true
            });
        }

        // 3. Cuotas por pagar (1 semana antes de la fecha límite) y Cartera en Mora (ADMIN, CONTADOR y MIEMBRO)
        if (isFinancialStaff || role == "MIEMBRO")
        {
            var filterUser = isFinancialStaff ? (int?)null : requesterUserId;
            var cartera = (await _paymentService.GetOverduePortfolioAsync(filterUser)).ToList();

            // Se paga mes vencido: se avisa de la cuota del periodo que ya terminó, no del que está en curso. Las cuotas
            // que ya pasaron la fecha límite van en la cartera en mora
            foreach (var titular in cartera)
            {
                foreach (var cuota in titular.Membresias.Where(m => m.CuotasPorPagar > 0 && m.CuotasVencidas == 0))
                {
                    var diasRestantes = (int)(cuota.FechaLimitePago.Date - today).TotalDays;
                    if (diasRestantes is < 0 or > DiasAntesDeLaFechaLimite)
                        continue;

                    panel.AlertasVencimiento1Semana.Add(new AlertNotificationItemDto
                    {
                        Tipo = "CUOTA_POR_PAGAR_7_DIAS",
                        Severidad = diasRestantes <= 2 ? "CRITICAL" : "WARNING",
                        UsuarioId = titular.UsuarioId,
                        NombreUsuario = titular.NombreCompleto,
                        Titulo = "Mensualidad por pagar",
                        Mensaje = $"La cuota de {titular.NombreCompleto} ({cuota.Plan}) del {cuota.PeriodoDesde:dd/MM/yyyy} al "
                            + $"{cuota.PeriodoHasta:dd/MM/yyyy} se paga hasta el {cuota.FechaLimitePago:dd/MM/yyyy}. "
                            + $"Saldo: {ColombianPesos.Format(cuota.PorPagarCOP)} COP.",
                        MontoAsociadoCOP = cuota.PorPagarCOP,
                        DiasRestantes = diasRestantes,
                        EsToastDirecto = role == "MIEMBRO"
                    });
                }
            }

            foreach (var mora in cartera.Where(o => o.MesesEnMora > 0 || o.DeudaAcumuladaCOP > 0))
            {
                var estadoEntreno = mora.AutorizadoEntrenarEnMora
                    ? "Autorizado para seguir entrenando"
                    : "Sin autorización de entrenamiento en mora";

                panel.AlertasCarteraEnMora.Add(new AlertNotificationItemDto
                {
                    Tipo = "CARTERA_EN_MORA",
                    Severidad = "CRITICAL",
                    UsuarioId = mora.UsuarioId,
                    NombreUsuario = mora.NombreCompleto,
                    // Se cuentan periodos del plan sin pagar, no meses calendario (un plan trimestral vence cada 90 días)
                    Titulo = $"Cartera en Mora ({mora.MesesEnMora} cuota(s) vencida(s))",
                    Mensaje = $"{mora.NombreCompleto} acumula una deuda de {ColombianPesos.Format(mora.DeudaAcumuladaCOP)} COP sin recargos ({estadoEntreno}).",
                    MontoAsociadoCOP = mora.DeudaAcumuladaCOP,
                    EsToastDirecto = role == "MIEMBRO"
                });
            }
        }

        return panel;
    }
}
