using Agenda.Application.Common;

namespace Agenda.UnitTests.Application;

/// <summary>La semana del negocio va de lunes a domingo (D-22).</summary>
public class BusinessCalendarTests
{
    [Theory]
    [InlineData("2026-12-07")] // lunes
    [InlineData("2026-12-10")] // jueves
    [InlineData("2026-12-13")] // domingo: es el último día de la semana, no el primero de la siguiente
    public void WeekStartOf_AnyDayOfTheWeek_ReturnsItsMonday(string date)
    {
        var monday = BusinessCalendar.WeekStartOf(DateOnly.Parse(date));

        Assert.Equal(new DateOnly(2026, 12, 7), monday);
    }

    [Fact]
    public void WeekStartOf_WeekThatCrossesTheYear_ReturnsTheMondayOfTheYearBefore()
    {
        var monday = BusinessCalendar.WeekStartOf(new DateOnly(2027, 1, 1)); // viernes

        Assert.Equal(new DateOnly(2026, 12, 28), monday);
    }
}
