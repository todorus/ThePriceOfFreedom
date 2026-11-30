using System.Reflection;

namespace InteractiveFiction.Domain.Tests;

/// <summary>
/// The compiler stops domain models from using Godot only while the project has no Godot reference. This
/// catches the reference itself: a GodotSharp package, or a project reference to the game or to the Godot
/// side of blipsblops, added to InteractiveFiction.Domain.csproj and then used. The pure BlipsAndBlops is allowed.
/// </summary>
public sealed class AssemblyBoundaryTests
{
    [Fact]
    public void Domain_ReferencesNoGodotNorGameAssembly()
    {
        var domain = Assembly.Load(new AssemblyName("InteractiveFiction.Domain"));

        var references = domain.GetReferencedAssemblies().Select(name => name.Name);

        Assert.DoesNotContain(references, IsForbidden);
    }

    private static bool IsForbidden(string? name) =>
        name is not null &&
        (name.StartsWith("Godot", StringComparison.Ordinal) ||
         name == "InteractiveFiction" ||
         name.StartsWith("BlipsAndBlops.", StringComparison.Ordinal));
}
