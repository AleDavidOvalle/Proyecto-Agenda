using Agenda.Domain.Appointments;
using Agenda.Domain.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;

namespace Agenda.UnitTests.Domain;

public class CancellationCodeTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    private static Appointment Book()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        return Appointment.Book(employee, service, Now.AddDays(3), new Customer("Ana", "ana@correo.com", "300"), Now);
    }

    [Fact]
    public void IssueCancellationCode_KeepsOnlyTheHash()
    {
        var appointment = Book();

        var code = appointment.IssueCancellationCode(Now);

        var issued = Assert.Single(appointment.CancellationCodes);
        Assert.NotEqual(code, issued.Hash);
        Assert.Equal(64, issued.Hash.Length); // SHA-256 en hexadecimal.
        Assert.True(appointment.MatchesCancellationCode(code));
    }

    [Fact]
    public void TheCodesOfBothEmails_AreValid()
    {
        // D-16: la confirmación y el recordatorio traen cada uno su código, y los dos links funcionan.
        var appointment = Book();
        var fromConfirmation = appointment.IssueCancellationCode(Now);
        var fromReminder = appointment.IssueCancellationCode(Now.AddDays(2));

        Assert.NotEqual(fromConfirmation, fromReminder);
        Assert.True(appointment.MatchesCancellationCode(fromConfirmation));
        Assert.True(appointment.MatchesCancellationCode(fromReminder));
    }

    [Fact]
    public void MatchesCancellationCode_AnotherCode_IsFalse()
    {
        var appointment = Book();
        appointment.IssueCancellationCode(Now);

        Assert.False(appointment.MatchesCancellationCode(LinkCode.Generate()));
        Assert.False(appointment.MatchesCancellationCode(""));
    }

    [Fact]
    public void MatchesCancellationCode_WithoutAnIssuedCode_IsFalse() =>
        Assert.False(Book().MatchesCancellationCode(LinkCode.Generate()));

    [Fact]
    public void Generate_IsUrlSafeAndDifferentEachTime()
    {
        var codes = Enumerable.Range(0, 100).Select(_ => LinkCode.Generate()).ToList();

        Assert.Equal(100, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[A-Za-z0-9_-]{43}$", code));
    }
}
