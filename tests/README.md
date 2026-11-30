# Tests

Each pure assembly has its own test project, and each test project references only the assembly it tests,
so a test can never lean on code its subject is not allowed to see:

| Project | Tests | Godot loaded |
| --- | --- | --- |
| `BlipsAndBlops.Tests/` | `addons/blipsblops/*/models/` (`BlipsAndBlops`) | no |
| `BlipsAndBlops.ArtPipeline.Tests/` | `addons/blipsblops_art_pipeline/models/` | GodotSharp is referenced (the plugin is one project); the models never call into it |
| `InteractiveFiction.Domain.Tests/` | `src/<feature>/models/` (`InteractiveFiction.Domain`) | no |

Inside a project the layout mirrors the production code: tests for `<module>/models/` belong in
`<module>/models/`, and fixtures and builders in `<module>/support/`. Game features follow the same rule in
`InteractiveFiction.Domain.Tests/<feature>/`. `BlipsAndBlops.Tests` and `InteractiveFiction.Domain.Tests` each carry an
`AssemblyBoundaryTests` that fails if the assembly gains a reference to Godot, the game, or the Godot side of
blipsblops.

Shared settings (xUnit v3 on Microsoft.Testing.Platform, `TestUsings.cs`) live in `Directory.Build.props`.

Run everything from the repository root; this builds the game and the boundary-check projects too:

```sh
dotnet test --solution InteractiveFiction.sln
```

Or one project, without Godot or the editor:

```sh
dotnet test --project tests/BlipsAndBlops.Tests/BlipsAndBlops.Tests.csproj
```

## Flaky tests

Tests known to fail intermittently are tagged `Category=Flaky` and marked explicit, so the default
run skips them. Run them on demand:

```sh
dotnet test --project tests/BlipsAndBlops.Tests/BlipsAndBlops.Tests.csproj --filter-trait "Category=Flaky" --explicit only
```

## Godot integration

The opt-in [traffic verification scene](godot/README.md) exercises the driving
scene, authored cars and physics with synchronous and deferred signal connections.
It runs in Godot rather than in the pure .NET test projects.
