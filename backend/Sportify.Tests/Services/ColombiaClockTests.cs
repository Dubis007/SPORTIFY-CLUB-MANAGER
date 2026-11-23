using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

public class ColombiaClockTests
{
    [Fact]
    public void ToColombiaTime_FromUtc_SubtractsFiveHoursForAmericaBogota()
    {
        var utcTime = new DateTime(2026, 11, 24, 2, 30, 0, DateTimeKind.Utc);
        var colombiaTime = ColombiaClock.ToColombiaTime(utcTime);

        Assert.Equal(new DateTime(2026, 11, 23, 21, 30, 0), colombiaTime);
        Assert.Equal(TimeSpan.FromHours(-5), ColombiaClock.UtcOffset);
    }

    [Theory]
    [InlineData(1, true, false, false)]
    [InlineData(7, true, false, false)]
    [InlineData(8, true, true, false)]
    [InlineData(15, true, true, false)]
    [InlineData(16, false, false, true)]
    [InlineData(28, false, false, true)]
    public void PaymentWindows_DaysOfMonth_MatchesFirst15DaysAndOneWeekEarlyAlertRules(
        int day,
        bool expectedInPaymentWindow,
        bool expectedInAlertWindow,
        bool expectedPastCutoff)
    {
        var date = new DateTime(2026, 11, day, 10, 0, 0);

        Assert.Equal(expectedInPaymentWindow, ColombiaClock.IsWithinMonthlyPaymentWindow(date));
        Assert.Equal(expectedInAlertWindow, ColombiaClock.IsWithinEarlyPaymentAlertWindow(date));
        Assert.Equal(expectedPastCutoff, ColombiaClock.IsPastMonthlyPaymentCutoff(date));
    }
}
