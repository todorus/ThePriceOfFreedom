using System.Reflection;
using BlipsAndBlops.EventBus.Model;

namespace BlipsAndBlops.Tests;

/// <summary>
/// The compiler stops pure code from using Godot only while the project has no Godot reference. This catches
/// the reference itself: a GodotSharp package, or a project reference to the game or the Godot half of
/// blipsblops, added to BlipsAndBlops.csproj and then used.
/// </summary>
public sealed class AssemblyBoundaryTests
{
    [Fact]
    public void BlipsAndBlops_ReferencesNoGodotNorGameAssembly()
    {
        var references = typeof(IDomainEvent).Assembly.GetReferencedAssemblies().Select(name => name.Name);

        Assert.DoesNotContain(references, IsForbidden);
    }

    private static bool IsForbidden(string? name) =>
        name is not null &&
        (name.StartsWith("Godot", StringComparison.Ordinal) ||
         name.StartsWith("InteractiveFiction", StringComparison.Ordinal) ||
         name.StartsWith("BlipsAndBlops.", StringComparison.Ordinal));
}
