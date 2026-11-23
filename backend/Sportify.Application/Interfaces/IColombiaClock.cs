using Sportify.Domain.Time;

namespace Sportify.Application.Interfaces;

/// <summary>
/// Abstracción inyectable del reloj oficial en zona horaria de Colombia (UTC-5) para servicios de aplicación y pruebas.
/// </summary>
public interface IColombiaClock
{
    DateTime Now { get; }
    DateTime Today { get; }
    DateTimeOffset NowOffset { get; }
    DateTime ToColombiaTime(DateTime dateTime);
    bool IsWithinMonthlyPaymentWindow(DateTime? colombiaDate = null);
    bool IsWithinEarlyPaymentAlertWindow(DateTime? colombiaDate = null);
    bool IsPastMonthlyPaymentCutoff(DateTime? colombiaDate = null);
}

public sealed class SystemColombiaClock : IColombiaClock
{
    public DateTime Now => ColombiaClock.Now;
    public DateTime Today => ColombiaClock.Today;
    public DateTimeOffset NowOffset => ColombiaClock.NowOffset;
    public DateTime ToColombiaTime(DateTime dateTime) => ColombiaClock.ToColombiaTime(dateTime);
    public bool IsWithinMonthlyPaymentWindow(DateTime? colombiaDate = null) => ColombiaClock.IsWithinMonthlyPaymentWindow(colombiaDate);
    public bool IsWithinEarlyPaymentAlertWindow(DateTime? colombiaDate = null) => ColombiaClock.IsWithinEarlyPaymentAlertWindow(colombiaDate);
    public bool IsPastMonthlyPaymentCutoff(DateTime? colombiaDate = null) => ColombiaClock.IsPastMonthlyPaymentCutoff(colombiaDate);
}
