using System.Reflection;

namespace Kaizen.UnitTests;

public sealed class ArchitectureTests
{
    [Theory]
    [InlineData("Kaizen.Domain")]
    [InlineData("Kaizen.Application", "Kaizen.Domain")]
    [InlineData("Kaizen.Infrastructure", "Kaizen.Application", "Kaizen.Domain")]
    public void Layer_references_only_the_layers_below(string layer, params string[] allowed)
    {
        var references = References(layer).Where(name => name.StartsWith("Kaizen.", StringComparison.Ordinal));

        Assert.Empty(references.Except(allowed));
    }

    [Theory]
    [InlineData("Kaizen.Domain")]
    [InlineData("Kaizen.Application")]
    public void Inner_layer_references_no_web_contract_or_database_package(string layer)
    {
        string[] forbidden = ["Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Microsoft.OpenApi", "Npgsql"];

        Assert.DoesNotContain(
            References(layer),
            name => forbidden.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
    }

    private static IEnumerable<string> References(string assembly) =>
        Assembly.Load(assembly).GetReferencedAssemblies().Select(reference => reference.Name!);
}
