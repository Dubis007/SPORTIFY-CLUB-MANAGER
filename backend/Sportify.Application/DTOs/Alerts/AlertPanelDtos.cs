using Sportify.Application.DTOs.Users;

namespace Sportify.Application.DTOs.Alerts;

public class AlertNotificationItemDto
{
    public string Tipo { get; set; } = string.Empty;
    public string Severidad { get; set; } = "INFO"; // INFO | WARNING | CRITICAL | CELEBRATION
    public int? UsuarioId { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public decimal? MontoAsociadoCOP { get; set; }
    public int? DiasRestantes { get; set; }
    public bool EsToastDirecto { get; set; }
}

public class AlertsPanelResponseDto
{
    public string RolSolicitante { get; set; } = string.Empty;
    public DateTime FechaHoraColombia { get; set; }
    public bool EnVentanaPagoPrimeros15Dias { get; set; }
    public bool EnVentanaAlertaTemprana8Al15 { get; set; }
    public bool RequiereActualizarDocumentoPropio { get; set; }
    public List<AlertNotificationItemDto> ToastsInmediatos { get; set; } = new();
    public List<AlertNotificationItemDto> AlertasVencimiento1Semana { get; set; } = new();
    public List<AlertNotificationItemDto> AlertasCarteraEnMora { get; set; } = new();
    public List<UpcomingBirthdayDto> AlertasCumpleanosCalendario7Dias { get; set; } = new();
}
