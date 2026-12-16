#nullable enable

#if TOOLS
using Godot;

namespace Injectra.Godot.Diagnostics;

/// <summary>Installs the editor debugger tab and its runtime message receiver.</summary>
[Tool]
public partial class InjectraEditorPlugin : EditorPlugin, ISerializationListener
{
	private const string AutoloadName = "InjectraDiagnostics";
	private const string AutoloadSetting = "autoload/" + AutoloadName;
	private const string BridgePath = "res://addons/injectra/Diagnostics/DiagnosticsBridge.cs";
	private InjectraDebuggerPlugin? _debugger;

	public override void _EnterTree()
	{
		if (!ProjectSettings.HasSetting(AutoloadSetting))
			AddAutoloadSingleton(AutoloadName, BridgePath);
		InstallDebugger();
	}

	public override void _ExitTree() => RemoveDebugger();

	// Managed callbacks and dictionaries cannot survive a tool assembly reload.
	public void OnBeforeSerialize() => RemoveDebugger();

	public void OnAfterDeserialize() => InstallDebugger();

	private void InstallDebugger()
	{
		if (_debugger is not null)
			return;
		if (!HasBridge())
		{
			GD.PushWarning($"Injectra Diagnostics requires the Autoload name '{AutoloadName}'. "
				+ "Check the Autoload entry and re-enable the plugin.");
			return;
		}

		_debugger = new InjectraDebuggerPlugin();
		AddDebuggerPlugin(_debugger);
	}

	private void RemoveDebugger()
	{
		if (_debugger is null)
			return;

		_debugger.ReleasePanels();
		RemoveDebuggerPlugin(_debugger);
		_debugger.Dispose();
		_debugger = null;
	}

	public override void _DisablePlugin()
	{
		if (HasBridge())
			RemoveAutoloadSingleton(AutoloadName);
	}

	private static bool HasBridge()
	{
		var path = ProjectSettings.GetSetting(AutoloadSetting, "").AsString().TrimPrefix("*");
		return path == BridgePath || (path.StartsWith("uid://") && ResourceUid.UidToPath(path) == BridgePath);
	}
}
#endif
