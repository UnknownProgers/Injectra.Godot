# Injectra.Godot benchmarks

Short microbenchmarks running on the Godot main thread with real nodes, the actual
`MethodInjector`, generated injection code and an Injectra container.
No runtime injector changes or simulated Godot types are required.

## Lazy scope installers on .NET 10 — 2026-12-16

A scope configured entirely in code now skips creating and enumerating an empty
Godot array. Reading `Installers` creates the array on demand. Scenes that supply
an installer array still use it, even when it is empty.

| Preparation suite | Before (ns/op) | After (ns/op) | Before (managed B/op) | After (managed B/op) |
| --- | ---: | ---: | ---: | ---: |
| Construct BenchmarkScope | 806.10 | 294.02 | 256 | 136 |
| Construct and prepare, four code registrations | 2694.61 | 2007.01 | 3816 | 3648 |

Medians of three runs using the preparation command below. The same full operation
measured 1878.92 ns and 3648 managed bytes in the container suite.

## InjectTree on .NET 10 — 2026-12-16

The traversal skips child collections for leaves and directly visits a single child.
With multiple children it keeps a snapshot so an injection method can reorder siblings
without skipping or repeating a node.

| Detached tree | Before (ns/op) | After (ns/op) | Before (managed B/op) | After (managed B/op) |
| --- | ---: | ---: | ---: | ---: |
| Single node | 325.22 | 64.57 | 168 | 0 |
| Chain of 32 nodes | 27121.37 | 3016.84 | 5376 | 0 |
| Root with 31 children | 31433.61 | 14639.34 | 5376 | 168 |

Each operation injects an existing tree of generated probes with one reused injector.
Creation and cleanup are excluded. The benchmark checks each node's call count.
Results are medians of three runs with seven samples of 512 traversals per run.
Use the optimized build described below and run from the repository root.

```sh
DOTNET_TieredCompilation=0 godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn -- tree
```

## Reflection arguments on .NET 10 — 2026-12-15

Each plan now caches a `MethodInvoker`. Calls with up to four arguments use a
local inline buffer. Longer signatures still allocate an array per call.
The benchmark passes three singleton references. Results are medians of three
runs with the same setup as the shared-plan measurements below.

| Injection | Before (ns/op) | After (ns/op) | Before (B/op) | After (B/op) |
| --- | ---: | ---: | ---: | ---: |
| Generated / warm | 46.09 | 45.14 | 0 | 0 |
| Reflection / warm | 67.38 | 51.90 | 48 | 0 |
| Generated / cold | 49.58 | 49.68 | 24 | 24 |
| Reflection / cold | 70.98 | 57.38 | 72 | 24 |

## Shared reflection plans on .NET 10 — 2026-12-15

Medians from three runs before and after the change, using the setup below.
Warmup prepares the plan for the benchmark type. A new injector can now reuse it.
The first lookup for an unfamiliar type still requires reflection.

| Injection | Before (ns/op) | After (ns/op) | Before (B/op) | After (B/op) |
| --- | ---: | ---: | ---: | ---: |
| Generated / warm | 45.14 | 46.09 | 0 | 0 |
| Reflection / warm | 68.95 | 67.38 | 48 | 48 |
| Generated / cold | 50.61 | 49.58 | 32 | 24 |
| Reflection / cold | 6088.08 | 70.98 | 6088 | 72 |

## .NET 10 baseline — 2026-12-15

Commit `1e547b7`, Injectra 0.9.1-alpha.1 from NuGet, Godot 4.6.1 .NET, SDK 10.0.116,
runtime 10.0.16, CachyOS Linux x64, AMD Ryzen 7 9800X3D. The project Autoload remained active.
The first nine cases measure injection, resolution and scene creation. The last eight are
separate controls from the preparation suite. Their times cannot be added together.

Each suite ran in three separate Godot processes. Each process reported the median of seven samples.
The table shows the median and range of those three time medians, plus the median managed bytes per
operation. Cleanup and native Godot allocations are excluded.

| Case | ns/op | Range of run medians (ns) | Managed B/op |
| --- | ---: | ---: | ---: |
| Generated / warm | 45.31 | 45.20–45.49 | 0 |
| Reflection / warm | 69.27 | 69.10–71.67 | 48 |
| Generated / cold | 50.76 | 50.71–50.86 | 32 |
| Reflection / cold | 6020.83 | 5964.03–6098.80 | 6088 |
| Singleton resolve | 8.89 | 8.84–8.91 | 0 |
| Transient resolve, 3 singleton deps | 20.01 | 19.98–20.24 | 24 |
| PackedScene instantiate, no DI | 1472.85 | 1466.52–1489.94 | 328 |
| SceneFactory instantiate + inject root | 1551.83 | 1549.26–1565.98 | 328 |
| Scope create + prepare, 4 registrations | 2481.25 | 2477.11–2567.61 | 3824 |
| Node construction only | 282.93 | 278.85–285.47 | 104 |
| BenchmarkScope construction only | 839.43 | 834.45–848.96 | 256 |
| Core build, 4 registrations | 793.79 | 782.17–807.23 | 2248 |
| Core build + lifecycle + initialize | 1550.51 | 1532.56–1552.65 | 4064 |
| Fresh injector, empty scope injection | 16.25 | 15.86–19.30 | 32 |
| Reused injector, empty scope injection | 9.80 | 9.76–10.07 | 0 |
| Full scope, injection discovery bypassed | 2257.30 | 2201.99–2317.23 | 3902.66 |
| Full scope, current implementation | 2753.24 | 2698.82–2763.91 | 3824 |

At baseline, a fresh injector discovered the reflection plan on every operation. Reusing the injector avoided
that discovery but still allocated an argument array. The generated path uses typed calls.
In the single-node scene test, both creation paths allocated 328 managed bytes per operation.

The same child scope operation measured 2.48 µs in the container suite and 2.75 µs in the preparation
suite. Compare changes within the same suite and run order. The older .NET 11 runs below used
different package versions and an independent root for scope creation.

## Run

From the repository root:

```sh
dotnet build Core/Core.csproj --configuration Debug --no-incremental -p:Optimize=true
export DOTNET_TieredCompilation=0
for run in 1 2 3; do
    godot --headless --path Core res://Benchmarks/InjectionBenchmarks.tscn
    godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn
    godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn -- preparation
done
```

Use the Godot **.NET** executable. `godot` above stands for its local path.
Check the runtime printed by each scene. If Godot loads a newer runtime, set `DOTNET_ROOT`
to an isolated .NET 10 installation for the Godot processes.
The editor configuration keeps editor-only addon APIs available; `Optimize=true`
enables compiler optimizations. Tiered compilation is disabled for reproducible
steady-state comparisons without JIT tier changes during short samples.
These numbers do not describe the initial JIT/startup cost of a normal game.

Select a group after `--`:

```sh
DOTNET_TieredCompilation=0 godot --headless --path Core res://Benchmarks/InjectionBenchmarks.tscn -- warm
DOTNET_TieredCompilation=0 godot --headless --path Core res://Benchmarks/InjectionBenchmarks.tscn -- cold
```

The default is `all`. Each case has 10,000 warm-up calls and seven samples:
100,000 operations per warm sample, 1,000 per cold sample. The table reports
median time, median managed bytes allocated on the current thread, and min/max
sample time. This is an in-engine stopwatch harness, not BenchmarkDotNet;
there are no statistical confidence intervals or subprocess isolation.

## Cases

- **Warm** reuses one injector.
- **Cold** creates a new injector for each operation. Only the injector is new.
  The shared plan, process, JIT and container are already warm.

Both paths call the same inherited `Construct` body with three references to one
registered singleton. Generated injection uses typed resolution; fallback uses
Type-based resolution, as in production. Node creation, container build, scene
traversal and destruction are outside the measured loop. Native validity checks
inside `MethodInjector.Inject` remain included. Delegate invocation and loop
cost remain included in both paths; no baseline subtraction is applied.

`InjectionProbe` is generated. Its nested subclass deliberately falls outside
the generator's supported target shapes and uses the reflection fallback. Its
inherited generated implementation rejects the different runtime type. Fallback
therefore also includes this failed fast-path check and one extra inheritance
level during initial plan discovery. The benchmark verifies both path selections
and dependency identities, then frees both nodes.

## Earlier local-source baseline — 2026-11-23

AMD Ryzen 7 9800X3D, Godot 4.6.1 stable Mono, .NET 11.0.0, Linux x64, optimized editor assembly,
`DOTNET_TieredCompilation=0`. Last of two consecutive runs:

| Case | ns/op | B/op | Min ns | Max ns |
|---|---:|---:|---:|---:|
| Generated / warm | 80.29 | 0 | 79.83 | 81.78 |
| Reflection / warm | 88.28 | 48 | 87.28 | 94.50 |
| Generated / cold | 103.66 | 112 | 101.46 | 105.88 |
| Reflection / cold | 30,987.25 | 12,168 | 30,482.29 | 32,001.11 |

The preceding run measured 80.74 / 91.66 ns warm and 102.78 / 31,053.42 ns cold.
This fixture shows the cost of preparing a reflection plan for a Node hierarchy;
it does not predict full scene-instantiation speed or every inheritance shape.

## Addon container and scene scenarios

```sh
DOTNET_TieredCompilation=0 godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn
```

Select `singleton`, `transient`, `factory` or `build` after `--` to run one case.
Same optimized build command and environment as above. The benchmark now creates child scopes under the demo project Autoload.
Earlier measurements below used an independent root and included lifecycle setup.

Four user registrations: three singleton services and a transient consumer with
three constructor dependencies. The consumer retains no fields, matching the
core benchmark's 24-byte object. Resolve uses the Type-based API, as in the core
comparison. The scope additionally installs its own scope instance, SceneFactory
and attaches to the project lifecycle. No Grove or Microsoft DI dependencies are added.

- Singleton/transient: resolve from one prepared scope's container.
- Factory: instantiate a loaded, single-node PackedScene through the scope's
  SceneFactory and inject its root using generated method injection. Three
  arguments reference the same singleton, as in the injection benchmark above.
- Build: create a fresh BenchmarkScope and call Prepare, including native Node
  creation, registrations, child lifecycle attachment and scope injection.
  The scope stays outside SceneTree: EnterTree/Ready/child callbacks are excluded.

Each case has 2,000 warm-up operations and seven samples. Resolve uses 100,000
operations per sample, factory 512, build 256. Results are retained in a
preallocated array until each sample ends, preventing discarded results and
allowing nodes/scopes to be freed **outside** the timed/allocated region. Delegate
calls and result-array writes remain included; array allocation, scene loading,
container warm-up and cleanup are excluded. Bytes are **managed** allocations;
native Godot memory is not measured. JIT compilation is warmed before sampling.
This harness is not equivalent to BenchmarkDotNet's measurement overhead.

Earlier local-source baseline on the same machine/environment, 2026-11-23, first successful full run:

| Case | Median ns/op | Managed B/op | Min ns | Max ns |
|---|---:|---:|---:|---:|
| Singleton resolve | 15.42 | 0 | 15.17 | 16.99 |
| Transient resolve, 3 singleton dependencies | 64.71 | 24 | 63.34 | 65.91 |
| SceneFactory instantiate + inject root | 1,605.90 | 320 | 1,585.57 | 1,730.77 |
| Scope create + prepare, 4 user registrations | 39,014.14 | 17,664 | 38,426.82 | 39,620.98 |

Second full run: 15.36 / 64.41 / 1,624.99 / 60,077.63 ns respectively, with
identical allocation counts. The build case had a wider 38,840.89–65,125.72 ns
sample range. A separate `-- build` run measured 38,504.63 ns median
(38,031.85–48,833.07 ns). Scope setup is noticeably noisier than warm resolves.

These results describe the addon in an optimized Godot editor build, with tiered
compilation disabled. They must not be read as a regression against the core
README's BenchmarkDotNet table: the harness/JIT settings differ, and scene
instantiation and full scope setup do substantially more work than a managed
factory and ContainerBuilder.Build. Use one harness and matching configurations
for a direct comparison.

## Published NuGet baseline — 2026-11-23

The addon and generator tests now unconditionally reference **Injectra
0.7.0-alpha.1** from NuGet. There is no local Core/Lifecycle project substitution.
The package includes `analyzers/dotnet/cs/Injectra.Generator.dll` automatically.
Godot method generation still comes from this repository's generator project.
Build and measurement commands remain as documented above.

| Addon scenario | Median ns/op | Managed B/op | Min ns | Max ns |
|---|---:|---:|---:|---:|
| Singleton resolve | 9.02 | 0 | 8.83 | 10.26 |
| Transient resolve, 3 singleton dependencies | 19.32 | 24 | 19.02 | 21.76 |
| SceneFactory instantiate + inject root | 1,557.66 | 320 | 1,551.08 | 1,714.66 |
| Scope create + prepare, 4 user registrations | 37,647.18 | 17,664 | 37,509.17 | 39,858.07 |

| Injection scenario | Median ns/op | Managed B/op | Min ns | Max ns |
|---|---:|---:|---:|---:|
| Generated / warm | 46.63 | 0 | 43.09 | 50.47 |
| Reflection / warm | 68.63 | 48 | 67.31 | 69.27 |
| Generated / cold | 65.06 | 112 | 64.27 | 69.07 |
| Reflection / cold | 31,206.12 | 12,168 | 30,316.94 | 31,539.74 |

These replace the local-source numbers above as the baseline for the published
Core dependency. The difference alone does not isolate the cause: dependency
build configuration and binary version are not controlled independently here.

## Scope preparation breakdown — 2026-11-23

Run the diagnostic group separately:

```sh
DOTNET_TieredCompilation=0 godot --headless --path Core res://Benchmarks/ContainerBenchmarks.tscn -- preparation
```

Same NuGet dependency and settings. Two consecutive runs confirmed the following
(second run shown). These are independent controls, not additive timed stages.

| Control | Median ns/op | Managed B/op |
|---|---:|---:|
| Node construction only | 303.54 | 104 |
| BenchmarkScope construction only | 853.80 | 272 |
| Core build, 4 registrations | 980.56 | 2,648 |
| Core build + lifecycle + initialize | 1,680.75 | 4,272 |
| Fresh injector, empty scope injection | 34,823.02 | 12,136 |
| Reused injector, empty scope injection | 15.56 | 0 |
| Full scope, injection discovery bypassed | 3,300.95 | 5,738.53 |
| Full scope, current implementation | 37,826.86 | 17,680 |

The bypass control explicitly implements the internal generated injection
contract on a benchmark-only subclass with no injection methods. It keeps scope
creation, service registrations, lifecycle and cleanup, skipping only injection
discovery. It is not a production optimization and does not test general
inheritance correctness. Root lifecycle controls do not include addon scope and
factory registrations, so their allocation totals must not be added together.

The first run measured 35,501 ns for fresh empty injection, 3,683 ns for bypass
and 39,353 ns for full scope. Full/bypass samples contain occasional long pauses
(up to approximately 63 microseconds) and the bypass allocation average is
fractional; do not treat their difference as an exact allocation profile.
The isolated reflection result is stable at 12,136 bytes per operation.

Cause: the generator emits no plan for types without injection methods. Scope
preparation creates a fresh MethodInjector, whose cache is instance-local.
Therefore each scope repeats GetMethods/attribute inspection over its complete
hierarchy, including Godot Node and GodotObject, only to discover an empty plan.
GetMethods arrays and reflection/LINQ bookkeeping allocate even when no methods
are selected. About 69% of the full scope's managed allocation and about 92% of
its time correspond to the isolated empty-injection control in this run.
The benchmark does not assign individual allocation stacks to those 12,136 bytes.

A narrow next optimization is to generate an empty plan for eligible Node types
with no injection methods, retaining exact runtime-type guards and fallback for
unsupported targets. Reflection plan caching across injectors and avoiding scans
of known framework bases are separate alternatives; neither is implemented here.

## Empty generated plans — 2026-11-23

The generator now emits an empty plan for eligible Node types without injection
methods. The existing exact-runtime-type guard remains: unsupported derived types
still reject an inherited plan and enter reflection fallback. No runtime injector
or container changes are required.

After the change, with the same NuGet dependency and measurement settings:

| Control | Before ns/op | After ns/op | Before managed B/op | After managed B/op |
|---|---:|---:|---:|---:|
| Fresh injector, empty scope injection | 34,823.02 | 32.66 | 12,136 | 112 |
| Reused injector, empty scope injection | 15.56 | 9.57 | 0 | 0 |
| Full scope | 37,826.86 | 2,351.99 | 17,680 | 5,656 |

A separate `-- build` run measured 3,032.58 ns (2,999.50–3,249.07 ns sample
range), also 5,656 managed bytes. Report roughly 2.35–3.03 microseconds rather
than treating the faster median as a fixed cost. This is about 12–16 times faster
than the prior full-scope baseline, with about 68% less managed allocation.

The manual no-injection control is now nested to remain outside automatic
generation. Its extra inheritance level and Godot wrapper bookkeeping make it
an approximate control, not an exact lower bound. The original before/after
BenchmarkScope measurements are the primary comparison.

Validation: 58 generator tests and the native Godot integration suite passed,
including inheritance, scene creation, lifecycle and diagnostics.

## Lazy reflection cache and SceneFactory baseline — 2026-11-23

MethodInjector now creates its reflection dictionary only upon the first
successful fallback plan preparation. Generated-only injectors allocate no
reflection cache. Runtime integration tests passed, including reflection,
generation, invalid signatures, scene creation and failure cleanup.

| Control | Previous managed B/op | Current managed B/op |
|---|---:|---:|
| Fresh injector, empty generated injection | 112 | 32 |
| Full scope | 5,656 | 5,576 |

Fresh empty injection measured 15.55 ns median; full scope measured 2,475.54 ns
in the preparation group and 3,173.33 ns in the full suite. This does not
establish a full-scope timing improvement beyond the observed sample variation.
The reproducible improvement is 80 fewer allocated bytes per injector.

The `factory` group now includes a direct PackedScene.Instantiate<T>() control
using the same loaded scene, main thread, delegate/retention harness and cleanup
outside measurement. No DI or injection is performed by that control.

| Operation | Run 1 median ns/op | Run 2 median ns/op | Managed B/op |
|---|---:|---:|---:|
| PackedScene instantiate, no DI | 1,477.74 | 1,449.00 | 320 |
| SceneFactory instantiate + generated root injection | 1,601.43 | 1,584.71 | 320 |

The difference between medians is approximately 124–136 ns, with no additional
managed bytes per operation in this warmed single-node fixture. Differences of
independent medians are an estimate, not a separately timed overhead or a
statistical confidence bound. Node creation accounts for most of the total;
these results do not cover tree traversal, parent attachment or child scopes.

## Reflection framework boundary — 2026-11-23

Fallback discovery now stops at System.Object or a class defined in the actual
GodotObject assembly. It does not skip user classes by namespace or name, and
still traverses custom ancestors, including those from other assemblies, before
that boundary. Godot framework classes cannot declare Injectra injection methods.

Same injection fixture, published Core package and measurement settings:

| Case | Previous median ns/op | Current median ns/op | Previous managed B/op | Current managed B/op |
|---|---:|---:|---:|---:|
| Reflection / cold | 31,206.12 | 5,924.98 | 12,168 | 6,088 |
| Reflection / warm | 68.63 | 68.03 | 48 | 48 |

A separate cold-only run measured 5,620.19 ns with the same 6,088 bytes. Cold
fallback is about 5.3–5.6 times faster in this fixture with half the managed
allocation. The previously implemented lazy cache does not change fallback's
allocation count because fallback still creates that dictionary.

Native integration tests passed. A new nested Node2D-derived test explicitly
uses reflection, checks an inherited virtual injection override and a leaf
injection method in base-first order, and repeats injection through the cached
plan. Existing invalid-method and explicit Resource injection tests still pass.
