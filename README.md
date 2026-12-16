<p align="center">
  <img src="Core/addons/injectra/icons/icon.png" alt="Injectra.Godot logo" width="120"/>
</p>

<h1 align="center">Injectra.Godot</h1>

<p align="center">
  Dependency injection for Godot C# games on .NET 10 LTS.
</p>

<p align="center">
  <a href="https://github.com/UnknownProgers/Injectra.Godot/releases">
    <img src="https://img.shields.io/github/v/release/UnknownProgers/Injectra.Godot?include_prereleases&amp;label=release" alt="GitHub Releases"/>
  </a>
  <a href="https://www.nuget.org/packages/Injectra.Godot/">
    <img src="https://img.shields.io/nuget/vpre/Injectra.Godot?label=NuGet" alt="Injectra.Godot on NuGet"/>
  </a>
</p>

Built on [Injectra](https://github.com/UnknownProgers/Injectra), which draws inspiration from
[VContainer](https://github.com/hadashiA/VContainer), [Zenject](https://github.com/modesttree/Zenject)
and [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime/tree/main/src/libraries/Microsoft.Extensions.DependencyInjection).

Injectra.Godot maps container lifetimes to the scene tree. It supports constructor injection
for C# services, generated method injection for nodes, and optional lifecycle dispatch from Godot.

[Core API](https://github.com/UnknownProgers/Injectra#registration-and-lookup-reference) ·
[Demo](Core/Demo) · [Generator](Generator/README.md) · [Benchmarks](Core/Benchmarks/README.md) · [MIT](LICENSE)

## Installation

Tested with Godot 4.6.1 .NET, `net10.0` and C# 14. Main thread only.

1. Extract the [release ZIP](https://github.com/UnknownProgers/Injectra.Godot/releases) at the project root so the addon lives at `res://addons/injectra/`.
2. Add the package references below to your game project. Match the generator version to the addon release.
   When upgrading, replace the `Injectra.Godot.Generation` reference with `Injectra.Godot`.
3. Build the project. Register one `InjectraProjectScope` scene under **Globals → Autoload**, before dependent Autoloads.
   The project scope is required even when running a single scene.

```xml
<ItemGroup>
	<PackageReference Include="Injectra" Version="0.9.1-alpha.1" />
	<PackageReference Include="Injectra.Godot" Version="0.10.0-alpha.1" PrivateAssets="all" />
</ItemGroup>
```

## Registration and injection

```csharp
using Injectra;
using Injectra.Godot;

public partial class LevelScope : InjectraScope
{
	protected override void Configure(ContainerBuilder builder)
	{
		builder.Register<CombatService>(Lifetime.Singleton).As<ICombatService>();
	}
}
```

```csharp
using Godot;
using Injectra;

public partial class Enemy : Node
{
	private ICombatService _combat = null!;

	[Inject]
	public void Construct(ICombatService combat) => _combat = combat;
}
```

Declare at most one public, synchronous `void` injection method per class. Base methods run first.
Overrides run once. Unsupported generator targets use reflection with cached method metadata.

## Scope settings

Both `InjectraScope` and `InjectraProjectScope` expose these settings in the Godot Inspector.

| Setting | Behavior |
| --- | --- |
| **Installers** | Ordered list of `ResourceInstaller` resources. Each registers services in this scope before `Configure` runs. Leave empty for code-only registration. |
| **Scene Registry** | Optional `InjectraSceneRegistry` mapping C# root types to packed scenes for `SceneFactory.Instantiate<T>()`. Missing mappings fall back to the parent scope. |
| **Injection → Root** (default) | Calls `[Inject]` methods on the scope node only. |
| **Injection → Tree** | Injects the scope first, then its existing descendants in parent-first order. Nested scopes use their own container and injection mode. |

For an `Enemy` under `LevelScope`, select **Tree** on the level to inject the enemy before its `_EnterTree()`.
Nodes added later require a separate injection pass. Use [SceneFactory](#scenefactory) when spawning them.

## Scope hierarchy

| Scope | Parent container |
| --- | --- |
| `InjectraProjectScope` | Project root, persistent across scene changes |
| `InjectraScope` loaded by Godot | Nearest ancestor scope, otherwise the project root |
| Scope instantiated by `SceneFactory` | The factory's container |

Local registrations override inherited contracts.
Parent singletons retain their original dependencies. Inherited transients resolve against the requesting scope.

A scope closes permanently on `_ExitTree()` or when freed while detached.
It disposes owned singletons and instances registered with `.OwnedByContainer()`.

## SceneFactory

Inject `SceneFactory` from the current scope to resolve dependencies before `AddChild()`.

```csharp
var enemy = factory.Instantiate<Enemy>(packedScene, parent);
var squad = factory.Instantiate<Node>(squadScene, parent, SceneInjection.Tree);
var detached = factory.Instantiate<Enemy>(packedScene);
```

The parent controls placement. The factory supplies the resolution context.
A scope root uses its own **Injection** setting. If injection fails, the factory frees the instance.

For type-based creation, map the exact root script to a scene in `InjectraSceneRegistry` and call
`factory.Instantiate<Enemy>(parent)`. Child registries can override inherited mappings.

## Lifecycle

Configure **Lifecycle** on `InjectraProjectScope`. All four settings default to enabled.
Override `ConfigureLifecycle` to register custom phases. The project scope calls it once during setup
only when **Enabled** is on, regardless of the three **Auto** settings.

| Setting | Automatic behavior | Manual control when disabled |
| --- | --- | --- |
| Enabled | Registers one `InjectraLifecycle` for the hierarchy | No lifecycle manager. Injection and disposal remain active. |
| Auto Initialize | Initializes after project injection | `lifecycle.Initialize()` |
| Auto Tick | Forwards `_Process` | `lifecycle.Tick(delta)` |
| Auto Physics Tick | Registers the physics phase and forwards `_PhysicsProcess` | No physics phase unless you register it in `ConfigureLifecycle`. |

Expose `IInitializable`, `IFrameTickable` or `IPhysicsTickable` explicitly on singleton or instance registrations.
Automatic updates wait for `IsInitialized`. Set these options before the project scope starts.

## Diagnostics

Enable **Injectra Diagnostics** under **Project Settings → Plugins**. During a run, open
**Debugger → Injectra → Refresh** to inspect scopes, registrations, overrides and constructor dependencies.
Inspection is read-only. The runtime works independently of the editor plugin.

## Export

For Godot 4.6.1 .NET, keep the game's `.sln` alongside its `.csproj` when exporting.
Debug exports support remote diagnostics. Release exports retain an inactive `DiagnosticsBridge`
for the Autoload, with no snapshot generation or editor UI code.
