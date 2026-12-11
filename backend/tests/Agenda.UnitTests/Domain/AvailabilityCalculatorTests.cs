using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;
using Agenda.Domain.Services;

namespace Agenda.UnitTests.Domain;

public class AvailabilityCalculatorTests
{
    // Colombia es UTC−5 todo el año: las 9:00 en Bogotá son las 14:00 UTC.
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateTime LongBefore = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Customer Customer = new("Ana Pérez", "ana@correo.com", "3001234567");

    private readonly Employee _employee = Employee.Create("Laura");
    private readonly Service _haircut = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);

    public AvailabilityCalculatorTests()
    {
        // Lunes de 9:00 a 12:00, con descanso de 10:00 a 10:30.
        _employee.SetWorkingHours(DayOfWeek.Monday, T("09:00"), T("12:00"));
        _employee.AddBreak(DayOfWeek.Monday, T("10:00"), T("10:30"));
        _employee.AssignService(_haircut.Id);
    }

    private static TimeOnly T(string value) => TimeOnly.Parse(value);

    /// <summary>Convierte una hora de Bogotá del lunes a UTC, para escribir las pruebas en hora local.</summary>
    private static DateTime Local(string time) =>
        TimeZoneInfo.ConvertTimeToUtc(Monday.ToDateTime(T(time)), Bogota);

    private static DateTime[] Local(params string[] times) => times.Select(Local).ToArray();

    private IReadOnlyList<DateTime> Calculate(Service service, IEnumerable<Appointment>? appointments = null, DateTime? nowUtc = null) =>
        AvailabilityCalculator.GetAvailableStarts(_employee, service, Monday, appointments ?? [], Bogota, nowUtc ?? LongBefore);

    private Appointment BookAt(string localTime, Service service) =>
        Appointment.Book(_employee, service, Local(localTime), Customer, LongBefore);

    [Fact]
    public void FreeDay_OffersEveryStartWhereTheServiceFits()
    {
        var expected = Local("09:00", "09:15", "09:30", "10:30", "10:45", "11:00", "11:15", "11:30");

        Assert.Equal(expected, Calculate(_haircut));
    }

    [Fact]
    public void ResultsAreInUtc()
    {
        var first = Calculate(_haircut)[0];

        Assert.Equal(DateTimeKind.Utc, first.Kind);
        Assert.Equal(new DateTime(2026, 12, 7, 14, 0, 0, DateTimeKind.Utc), first);
    }

    [Fact]
    public void LongerService_IsNotCutByTheBreakOrTheEndOfTheDay()
    {
        var longService = Service.Create("Corte y barba", TimeSpan.FromMinutes(45), 40_000m);
        _employee.AssignService(longService.Id);

        Assert.Equal(Local("09:00", "09:15", "10:30", "10:45", "11:00", "11:15"), Calculate(longService));
    }

    [Fact]
    public void TakenAppointment_BlocksEveryStartThatWouldOverlapIt()
    {
        var taken = BookAt("11:00", _haircut); // Ocupa de 11:00 a 11:30.

        var result = Calculate(_haircut, [taken]);

        // 10:45 se cruzaría con ella; 10:30 termina justo cuando empieza y 11:30 empieza justo cuando termina.
        Assert.Equal(Local("09:00", "09:15", "09:30", "10:30", "11:30"), result);
    }

    [Fact]
    public void CancelledAppointment_FreesItsTime()
    {
        var cancelled = BookAt("11:00", _haircut);
        cancelled.CancelByBusiness(Guid.NewGuid(), LongBefore);

        Assert.Equal(Calculate(_haircut), Calculate(_haircut, [cancelled]));
    }

    [Fact]
    public void AppointmentOfAnotherEmployee_DoesNotBlock()
    {
        var other = Employee.Create("Pedro");
        other.AssignService(_haircut.Id);
        var appointmentOfOther = Appointment.Book(other, _haircut, Local("09:00"), Customer, LongBefore);

        Assert.Equal(Calculate(_haircut), Calculate(_haircut, [appointmentOfOther]));
    }

    [Fact]
    public void StartsWithLessThanOneHourNotice_AreNotOffered()
    {
        var nowUtc = Local("08:30"); // La primera hora posible es 9:30.

        Assert.Equal(Local("09:30", "10:30", "10:45", "11:00", "11:15", "11:30"), Calculate(_haircut, nowUtc: nowUtc));
    }

    [Fact]
    public void DayOff_HasNoStarts()
    {
        _employee.AddDayOff(Monday);

        Assert.Empty(Calculate(_haircut));
    }

    [Fact]
    public void ServiceTheEmployeeDoesNotOffer_HasNoStarts()
    {
        var massage = Service.Create("Masaje", TimeSpan.FromMinutes(60), 80_000m);

        Assert.Empty(Calculate(massage));
    }

    [Fact]
    public void InactiveService_HasNoStarts()
    {
        _haircut.Deactivate();

        Assert.Empty(Calculate(_haircut));
    }

    [Fact]
    public void LocalTimeThatDoesNotExistBecauseOfDaylightSaving_IsSkipped()
    {
        // Zona inventada que adelanta el reloj de 2:00 a 3:00 el primer lunes de diciembre.
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 12, 1, DayOfWeek.Monday),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 12, 31));
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.Zero, "Test", "Test", "Test DST", [rule]);
        _employee.SetWorkingHours(DayOfWeek.Monday, T("01:00"), T("12:00"));

        var result = AvailabilityCalculator.GetAvailableStarts(_employee, _haircut, Monday, [], zone, LongBefore);

        // De 2:00 a 2:45 no existen; 1:30 sí se ofrece, aunque termina después del salto del reloj.
        var localStarts = result.Select(r => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(r, zone))).ToList();
        Assert.Contains(T("01:30"), localStarts);
        Assert.DoesNotContain(T("02:00"), localStarts);
        Assert.DoesNotContain(T("02:45"), localStarts);
        Assert.Contains(T("03:00"), localStarts);
    }
}
