# Injectra.Godot benchmarks

Measured on 2026-12-16 at commit `61ed90c` with Godot 4.6.1 .NET, Injectra 0.9.1-alpha.1,
.NET SDK 10.0.116 and runtime 10.0.16 on CachyOS Linux x64 (AMD Ryzen 7 9800X3D).

Each result is the median of three independent Godot runs, each reporting the median of seven samples.
Allocations cover managed memory on the main thread. Cleanup and native allocations are excluded.

## Injection

Warm reuses one injector. Cold creates a new injector for an already known type.
Both paths inject three singleton arguments. Initial reflection discovery is excluded.

| Case | ns/op | Managed B/op |
| --- | ---: | ---: |
| Generated / warm | 45.09 | 0 |
| Reflection / warm | 51.87 | 0 |
| Generated / cold | 49.62 | 24 |
| Reflection / cold | 56.96 | 24 |

## Container and scenes

The scene has one node. The child scope uses four code registrations and no resource installers.

| Case | ns/op | Managed B/op |
| --- | ---: | ---: |
| Singleton resolve | 8.80 | 0 |
| Transient resolve, 3 singleton deps | 19.55 | 24 |
| PackedScene instantiate, no DI | 1451.32 | 328 |
| SceneFactory instantiate + inject root | 1527.88 | 328 |
| Scope create + prepare, 4 registrations | 1899.27 | 3648 |

## Scope preparation

These cases run independently. Their timings are not additive.

| Case | ns/op | Managed B/op |
| --- | ---: | ---: |
| Node construction only | 280.51 | 104 |
| BenchmarkScope construction only | 296.86 | 136 |
| Core build, 4 registrations | 778.42 | 2248 |
| Core build + lifecycle + initialize | 1518.06 | 4064 |
| Fresh injector, empty scope injection | 15.70 | 24 |
| Reused injector, empty scope injection | 9.79 | 0 |
| Full scope, injection discovery bypassed | 1711.34 | 3725.75 |
| Full scope, current implementation | 2020.99 | 3648 |

## Tree traversal

Each traversal injects an existing detached tree. Width is the maximum number of children per node.

| Case | ns/op | Managed B/op |
| --- | ---: | ---: |
| InjectTree, nodes=1, width=1 | 64.57 | 0 |
| InjectTree, nodes=32, width=1 | 3036.48 | 0 |
| InjectTree, nodes=32, width=31 | 15460.57 | 168 |

## Reproduce

Run from the repository root with the Godot .NET executable available as `godot`.
Check the runtime printed by each scene. If necessary, point `DOTNET_ROOT` at an isolated .NET 10 installation.

```sh
dotnet build Core/Core.csproj --configuration Debug --no-incremental -p:Optimize=true
export DOTNET_TieredCompilation=0
for run in 1 2 3; do
    godot --headless --path Core res://Benchmarks/InjectionBenchmarks.tscn
    godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn
    godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn -- preparation
    godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn -- tree
done
```
