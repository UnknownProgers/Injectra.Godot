#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using VariantArray = Godot.Collections.Array;

namespace Injectra.Godot.Diagnostics;

/// <summary>Captures diagnostics only when the connected editor requests a refresh.</summary>
public partial class DiagnosticsBridge : Node
{
	// The Autoload script must still resolve in release exports.
#if TOOLS || DEBUG
	// Reading an ID captures the entire subtree. Cache only the stable ID without retaining the container.
	private static readonly ConditionalWeakTable<Container, StrongBox<int>> ContainerIds = new();
	private bool _registered;

	public override void _EnterTree()
	{
		ProcessMode = ProcessModeEnum.Disabled;
		if (!EngineDebugger.IsActive() || EngineDebugger.HasCapture("injectra"))
			return;

		EngineDebugger.RegisterMessageCapture("injectra", Callable.From<string, VariantArray, bool>(Capture));
		_registered = true;
	}

	public override void _ExitTree()
	{
		if (!_registered)
			return;

		// A deferred refresh may still run after this node leaves the tree.
		_registered = false;
		EngineDebugger.UnregisterMessageCapture("injectra");
	}

	private bool Capture(string message, VariantArray data)
	{
		if (message != "refresh")
			return false;

		// The debugger can poll while a scope is still being prepared. Capture on the next idle turn.
		Callable.From(SendSnapshot).CallDeferred();
		return true;
	}

	private void SendSnapshot()
	{
		if (!_registered || !EngineDebugger.IsActive())
			return;

		EngineDebugger.SendMessage("injectra:snapshot", CaptureTree(GetTree().Root));
	}

	internal static VariantArray CaptureTree(Node sceneRoot)
	{
		var project = InjectraProjectScope.Active;
		if (project?.PreparedContainer is not { } root || !project.IsInsideTree())
			return DiagnosticsData.Capture([]);

		var paths = new Dictionary<int, string>();
		CollectScopes(sceneRoot);
		return DiagnosticsData.Capture([(project.GetPath().ToString(), root)], paths);

		void CollectScopes(Node node)
		{
			if (node is InjectraScope { PreparedContainer: { } container })
			{
				var id = ContainerIds.GetValue(container, static key => new StrongBox<int>(key.GetDiagnostics().Id)).Value;
				paths.Add(id, node.GetPath().ToString());
			}

			var count = node.GetChildCount(includeInternal: true);
			for (var i = 0; i < count; i++)
				CollectScopes(node.GetChild(i, includeInternal: true));
		}
	}
#endif
}
