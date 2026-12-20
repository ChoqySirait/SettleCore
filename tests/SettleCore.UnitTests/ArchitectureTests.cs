using System.Reflection;

namespace SettleCore.UnitTests;

public class ArchitectureTests
{
    [Fact]
    public void Domain_Should_Not_Reference_Application_Infrastructure_Or_Api()
    {
        Assembly domainAssembly = typeof(global::SettleCore.Domain.AssemblyReference).Assembly;
        string[] referencedAssemblyNames = domainAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain("SettleCore.Application", referencedAssemblyNames);
        Assert.DoesNotContain("SettleCore.Infrastructure", referencedAssemblyNames);
        Assert.DoesNotContain("SettleCore.Api", referencedAssemblyNames);
    }
}
