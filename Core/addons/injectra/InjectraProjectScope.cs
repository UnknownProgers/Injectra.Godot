#nullable enable

using System;
using Godot;

namespace Injectra.Godot;

/// <summary>Provides the application container. Add its scene as an Autoload before other dependent Autoloads.</summary>
/// <remarks>Only one project scope can be active. Ordinary scopes without an explicit parent inherit its container.</remarks>
[GlobalClass]
[Icon("res://addons/injectra/icons/scope.svg")]
public partial class InjectraProjectScope : InjectraScope
{
	internal static InjectraProjectScope? Active { get; private set; }

	/// <summary>Starts the project container from its configured Autoload entry.</summary>
	public override void _EnterTree()
	{
		if (GetParent() != GetTree().Root || !ProjectSettings.HasSetting($"autoload/{Name}"))
			throw new InvalidOperationException("Register the InjectraProjectScope scene in Project Settings > Globals > Autoload.");

		base._EnterTree();
	}

	internal void Activate()
	{
		if (Active is not null && !ReferenceEquals(Active, this))
			throw new InvalidOperationException("Only one project scope can be active.");

		Active = this;
	}

	internal void Deactivate()
	{
		if (ReferenceEquals(Active, this))
			Active = null;
	}
}
