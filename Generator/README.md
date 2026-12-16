# Injectra.Godot

Compiler-only method injection for the Injectra Godot addon. This package is a Roslyn analyzer, not a runtime library.
It requires the addon sources containing `IGeneratedInjectable`; ordinary Injectra services still use constructor injection.

The generator emits inherited injection plans for top-level, nongeneric partial Node classes.
Each declaring class may have at most one injection method, otherwise compiler error `IGG001` is reported.
Overrides inherit `[Inject]`. Repeating the attribute does not change behavior: the virtual slot runs once.
An override plus another local injection method is a duplicate whether or not the override repeats the attribute.
Plans preserve base-to-derived slot order; hidden methods have separate calls through their declaring types.
An implemented public `partial` method can carry `[Inject]` on its declaration or implementation.
The generated plan calls it once. Eligible types without injection methods receive an empty plan.
Each plan accepts only its exact runtime type and resolves dependencies from the current scope.

The addon uses reflection for nested, generic, file-local or non-partial targets and for nodes
with custom base classes from other assemblies. It also falls back when a direct call could select
the wrong overload on a closed generic base, be omitted by `[Conditional]`, or trigger a blocked
obsolete or experimental API diagnostic.

The generator is built separately from the game; only its generated C# code becomes part of the game assembly.
Requires a C# Godot .NET project with the matching addon sources installed. The current addon targets .NET 10.
Install alongside the matching addon release:

```xml
<PackageReference Include="Injectra.Godot" Version="0.10.0-alpha.1" PrivateAssets="all"/>
```

When upgrading, remove `Injectra.Godot.Generation` before adding `Injectra.Godot`. Both packages supply the same generator.

No manual analyzer references are needed. Install `Injectra` separately for the runtime container and constructor generation.
See the [addon repository](https://github.com/UnknownProgers/Injectra.Godot) for runtime setup.

`IGG002` rejects invalid local Node injection signatures: non-public/static, non-void, async, generic methods,
and by-reference, ref-struct, pointer/function-pointer or variable-argument parameters.
It applies to abstract bases, overrides and unsupported target shapes too. Valid unsupported shapes continue to use reflection fallback.
This package targets Node method injection; ordinary C# services use the base Injectra constructor generator.
