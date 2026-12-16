#nullable enable

using System;
using Godot;
using Injectra.Lifecycle;

namespace Injectra.Godot;

/// <summary>Provides the application container. Add its scene as an Autoload before other dependent Autoloads.</summary>
/// <remarks>Only one project scope can be active. Ordinary scopes without an explicit parent inherit its container.</remarks>
[GlobalClass]
[Icon("res://addons/injectra/icons/scope.svg")]
public partial class InjectraProjectScope : InjectraScope
{
	private InjectraLifecycle? _lifecycle;

	/// <summary>Register one lifecycle manager for the project and its children.</summary>
	[ExportGroup("Lifecycle")]
	[Export]
	public bool Enabled { get; set; } = true;

	/// <summary>Initialize after project injection. Otherwise call InjectraLifecycle.Initialize manually.</summary>
	[Export]
	public bool AutoInitialize { get; set; } = true;

	/// <summary>Forward Godot frames to the initialized manager.</summary>
	[Export]
	public bool AutoTick { get; set; } = true;

	/// <summary>Register the physics phase and forward Godot physics steps. Disable to omit the phase or register it manually.</summary>
	[Export]
	public bool AutoPhysicsTick { get; set; } = true;

	internal static InjectraProjectScope? Active { get; private set; }

	/// <summary>Starts the project container from its configured Autoload entry.</summary>
	public override void _EnterTree()
	{
		if (GetParent() != GetTree().Root || !ProjectSettings.HasSetting($"autoload/{Name}"))
			throw new InvalidOperationException("Register the InjectraProjectScope scene in Project Settings > Globals > Autoload.");

		base._EnterTree();
	}

	/// <summary>Apply dispatch settings after Godot enables overridden process callbacks.</summary>
	public override void _Ready()
	{
		SetProcess(Enabled && AutoTick);
		SetPhysicsProcess(Enabled && AutoPhysicsTick);
	}

	/// <summary>Registers custom phases once during project preparation when Lifecycle is enabled.</summary>
	protected virtual void ConfigureLifecycle(InjectraLifecycle lifecycle)
	{
	}

	internal void BuildRoot(string? containerName)
	{
		if (Active is not null && !ReferenceEquals(Active, this))
			throw new InvalidOperationException("Only one project scope can be active.");

		Active = this;
		var builder = new ContainerBuilder(containerName);
		Install(builder, null);
		if (Enabled)
			builder.UseLifecycle(lifecycle =>
			{
				if (AutoPhysicsTick)
					lifecycle.RegisterPhase<IPhysicsTickable, double>(static (service, delta) => service.PhysicsTick(delta));

				ConfigureLifecycle(lifecycle);
			});

		builder.Build(InjectNodes);
		if (!Enabled)
			return;

		_lifecycle = Container.Resolve<InjectraLifecycle>();
		if (AutoInitialize)
			_lifecycle.Initialize();
	}

	/// <summary>Dispatches automatic frames after lifecycle initialization.</summary>
	public override void _Process(double delta)
	{
		if (AutoTick && _lifecycle is { IsInitialized: true })
			_lifecycle.Tick(delta);
	}

	/// <summary>Dispatches automatic physics steps after lifecycle initialization.</summary>
	public override void _PhysicsProcess(double delta)
	{
		if (AutoPhysicsTick && _lifecycle is { IsInitialized: true })
			_lifecycle.Dispatch<IPhysicsTickable, double>(delta);
	}

	internal void Deactivate()
	{
		_lifecycle = null;
		if (ReferenceEquals(Active, this))
			Active = null;
	}
}
