using Agenda.Domain.Common;
using Agenda.Domain.Services;

namespace Agenda.UnitTests.Domain;

public class ServiceTests
{
    [Fact]
    public void Create_ValidData_StartsActive()
    {
        var service = Service.Create("  Corte de cabello ", TimeSpan.FromMinutes(30), 25_000m);

        Assert.Equal("Corte de cabello", service.Name);
        Assert.True(service.IsActive);
        Assert.NotEqual(Guid.Empty, service.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-15)]
    [InlineData(10)]
    [InlineData(40)]
    public void Create_DurationNotMultipleOf15_Throws(int minutes) =>
        Assert.Throws<DomainException>(() => Service.Create("Corte", TimeSpan.FromMinutes(minutes), 25_000m));

    [Fact]
    public void Create_NegativePrice_Throws() =>
        Assert.Throws<DomainException>(() => Service.Create("Corte", TimeSpan.FromMinutes(30), -1m));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_Throws(string name) =>
        Assert.Throws<DomainException>(() => Service.Create(name, TimeSpan.FromMinutes(30), 25_000m));

    [Fact]
    public void Deactivate_KeepsTheServiceButMarksItInactive()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);

        service.Deactivate();

        Assert.False(service.IsActive);
    }

    [Fact]
    public void EnsureBookable_OnlyFailsWhenInactive()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        service.EnsureBookable();

        service.Deactivate();

        var error = Assert.Throws<DomainException>(service.EnsureBookable);
        Assert.Equal("Este servicio ya no está disponible.", error.Message);
    }
}
