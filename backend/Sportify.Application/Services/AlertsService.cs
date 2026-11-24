using Sportify.Application.DTOs.Alerts;
using Sportify.Application.Interfaces;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class AlertsService : IAlertsService
{
    private readonly IUserService _userService;
    private readonly IMembershipService _membershipService;
    private readonly IPaymentService _paymentService;

    public AlertsService(
        IUserService userService,
        IMembershipService membershipService,
        IPaymentService paymentService)
    {
        _userService = userService;
        _membershipService = membershipService;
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
        var isFinancialStaff = role is "ADMIN" or "CONTADOR";

        var panel = new AlertsPanelResponseDto
        {
            RolSolicitante = role,
            FechaHoraColombia = nowColombia,
            EnVentanaPagoPrimeros15Dias = ColombiaClock.IsWithinMonthlyPaymentWindow(today),
            EnVentanaAlertaTemprana8Al15 = ColombiaClock.IsWithinEarlyPaymentAlertWindow(today)
        };

        // 1. Verificar si el propio usuario tiene documento provisional pendiente de actualización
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

        // 3. Alertas de Vencimiento (1 semana antes / ventana días 8 al 15) y Cartera en Mora (ADMIN, CONTADOR y MIEMBRO)
        if (isFinancialStaff || role == "MIEMBRO")
        {
            var memberships = isFinancialStaff
                ? (await _membershipService.GetAllMembershipsAsync()).ToList()
                : (await _membershipService.GetMembershipsByUserAsync(requesterUserId)).ToList();

            foreach (var m in memberships)
            {
                var diasParaVencer = (int)(m.FechaFin.Date - today).TotalDays;
                var venceEnUnaSemana = m.Estado == "ACTIVA" && diasParaVencer is >= 0 and <= 7;
                var enAlertaDia15 = panel.EnVentanaAlertaTemprana8Al15 && m.Estado == "PENDIENTE";

                if (venceEnUnaSemana || enAlertaDia15)
                {
                    var diasAl15 = Math.Max(0, 15 - today.Day);
                    var diasMostrar = venceEnUnaSemana ? diasParaVencer : diasAl15;

                    panel.AlertasVencimiento1Semana.Add(new AlertNotificationItemDto
                    {
                        Tipo = venceEnUnaSemana ? "VENCIMIENTO_MEMBRESIA_7_DIAS" : "VENTANA_PAGO_MENSUAL_8_AL_15",
                        Severidad = diasMostrar <= 2 ? "CRITICAL" : "WARNING",
                        UsuarioId = m.UsuarioId,
                        NombreUsuario = m.UsuarioNombre,
                        Titulo = "Alerta Temprana de Vencimiento de Mensualidad (1 Semana)",
                        Mensaje = venceEnUnaSemana
                            ? $"La membresía ({m.PlanNombre}) de {m.UsuarioNombre} vence en {diasParaVencer} día(s) ({m.FechaFin:dd/MM/yyyy})."
                            : $"Recordatorio: Las mensualidades se pagan los primeros 15 días del mes. Quedan {diasAl15} día(s) para la fecha límite del día 15.",
                        DiasRestantes = diasMostrar,
                        EsToastDirecto = role == "MIEMBRO"
                    });
                }
            }

            var filterUser = isFinancialStaff ? (int?)null : requesterUserId;
            var overdueList = (await _paymentService.GetOverduePortfolioAsync(filterUser))
                .Where(o => o.MesesEnMora > 0 || o.DeudaAcumuladaCOP > 0)
                .ToList();

            foreach (var mora in overdueList)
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
                    Mensaje = $"{mora.NombreCompleto} acumula una deuda de ${mora.DeudaAcumuladaCOP:N0} COP sin recargos ({estadoEntreno}).",
                    MontoAsociadoCOP = mora.DeudaAcumuladaCOP,
                    EsToastDirecto = role == "MIEMBRO"
                });
            }
        }

        return panel;
    }
}
