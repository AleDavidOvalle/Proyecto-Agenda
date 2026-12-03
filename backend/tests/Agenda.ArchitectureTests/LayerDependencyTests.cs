using System.Reflection;
using NetArchTest.Rules;

namespace Agenda.ArchitectureTests;

public class LayerDependencyTests
{
    private static readonly Assembly DomainAssembly = typeof(Agenda.Domain.AssemblyReference).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Agenda.Application.AssemblyReference).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Agenda.Infrastructure.AssemblyReference).Assembly;
    private static readonly Assembly ApiAssembly = typeof(Agenda.Api.AssemblyReference).Assembly;

    [Fact]
    public void Domain_ShouldNotDependOnOtherLayers()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Agenda.Application", "Agenda.Infrastructure", "Agenda.Api",
                                 "Microsoft.EntityFrameworkCore")
            .GetResult();

        AssertSuccess(result);
    }

    [Fact]
    public void Application_ShouldOnlyDependOnDomain()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Agenda.Infrastructure", "Agenda.Api",
                                 "Microsoft.EntityFrameworkCore")
            .GetResult();

        AssertSuccess(result);
    }

    [Fact]
    public void Infrastructure_ShouldNotDependOnApi()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn("Agenda.Api")
            .GetResult();

        AssertSuccess(result);
    }

    [Fact]
    public void Controllers_ShouldNotDependOnInfrastructure()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace("Agenda.Api.Controllers")
            .ShouldNot()
            .HaveDependencyOn("Agenda.Infrastructure")
            .GetResult();

        AssertSuccess(result);
    }

    private static void AssertSuccess(TestResult result) =>
        Assert.True(result.IsSuccessful,
            "Tipos que violan la regla: " + string.Join(", ", result.FailingTypeNames ?? []));
}
