#if TOOLS
using System;
using System.Linq;
using Godot;
using Injectra.Godot.Diagnostics;

namespace Injectra.Godot.Tests;

internal static class DiagnosticsTests
{
	internal static void Run(Node parent)
	{
		CaptureIsReadOnlyAndIncludesSiblingContainers();
		AllScopesHaveTheirActualPaths(parent);
		PanelShowsDetailsAndClearsWhenStopped(parent);
		DiagnosticsTreeTests.Run(parent);
		EmptySnapshotIsHandled(parent);
		GD.Print("PASS: editor diagnostics payload, read-only capture, tree rendering and session cleanup.");
	}

	internal static void RunCrossPlacedScopes(Node parent)
	{
		Check(InjectraProjectScope.Active is not null, "The project Autoload must be active.");
		var source = new InjectraScope { Name = "SourceScope" };
		var placement = new InjectraScope { Name = "PlacementScope" };
		parent.AddChild(source);
		parent.AddChild(placement);
		using var scene = new PackedScene();
		var template = new InjectraScope { Name = "CrossPlaced" };
		Check(scene.Pack(template) == Error.Ok, "Packing the cross-placed scope failed.");
		template.Free();
		var child = source.Container.Resolve<SceneFactory>().Instantiate<InjectraScope>(scene, placement);

		var rows = DiagnosticsBridge.CaptureTree(parent.GetTree().Root)[1].AsGodotArray();
		var childPath = $"Scope path: {child.GetPath()}\n";
		var childRow = rows.Select(value => value.AsGodotArray()).Single(row => row[5].AsString().Contains(childPath));
		var ownerRow = rows[childRow[0].AsInt32()].AsGodotArray();

		Check(ownerRow[5].AsString().Contains($"Scope path: {source.GetPath()}\n"),
			"The factory scope must remain the DI parent across branches.");
		Check(!ownerRow[5].AsString().Contains($"Scope path: {placement.GetPath()}\n"),
			"The placement scope must not replace the DI parent.");
		source.Free();
		placement.Free();
		GD.Print("PASS: cross-placed scope paths under one project root.");
	}

	private static void CaptureIsReadOnlyAndIncludesSiblingContainers()
	{
		var calls = 0;
		var builder = new ContainerBuilder();
		builder.Register<PendingService>(_ =>
		{
			calls++;
			return new PendingService();
		}, Lifetime.Singleton);
		builder.RegisterInstance(new ExistingService());
		using var root = builder.Build();
		using var child = root.CreateChild(local => local.Register<ChildService>(Lifetime.Singleton));
		using var sibling = root.CreateChild();
		using var grandchild = child.CreateChild();

		var packet = DiagnosticsData.Capture([("/root/ProjectScope", root)]);
		var text = packet[0].AsString();
		var rows = packet[1].AsGodotArray();

		Check(calls == 0, "Inspection must not invoke a factory.");
		Check(text.Contains("Container #4"), "The snapshot must include sibling and grandchild containers.");
		Check(text.Contains("Dependencies: unknown (factory)"), "Factory boundaries must be explicit.");
		var existing = rows.Select(value => value.AsGodotArray()).Single(row => row[1].AsString() == nameof(ExistingService));
		var pending = rows.Select(value => value.AsGodotArray()).Single(row => row[1].AsString() == nameof(PendingService));
		Check(existing[2].AsString() == "● Created", "Existing instances must remain created.");
		Check(pending[2].AsString() == "○ Registered", "Pending registrations must remain pending.");
		Check(existing[5].AsString().Contains("Ownership: External"), "Details must report actual ownership.");
	}

	private static void AllScopesHaveTheirActualPaths(Node parent)
	{
		var project = InjectraProjectScope.Active!;
		Check(project.Container.Name == project.Name.ToString(), "The root container must use the Autoload name.");
		var level = new InjectraScope { Name = "DiagnosticLevel" };
		var inventory = new InjectraScope { Name = "Inventory" };
		var combat = new InjectraScope { Name = "Combat" };
		var preview = new InjectraScope { Name = "Preview" };
		parent.AddChild(level);
		level.AddChild(inventory);
		level.AddChild(combat);
		inventory.AddChild(preview);
		using var plainContainer = inventory.Container.CreateChild();
		var detachedScope = new InjectraScope { Name = "Detached" };
		detachedScope.Prepare(parentContainer: inventory.Container);

		// Native node order must not determine which DI container receives a scope path.
		level.MoveChild(combat, 0);
		var packet = DiagnosticsBridge.CaptureTree(parent.GetTree().Root);
		var inventoryId = inventory.Container.GetDiagnostics().Id;
		Check(packet[0].AsString().Contains($"Container #{inventoryId} (Inventory)"),
			"The copied tree must include the child container name.");
		var rows = packet[1].AsGodotArray();
		foreach (var scope in new[] { level, inventory, combat, preview })
		{
			var id = scope.Container.GetDiagnostics().Id;
			var path = scope.GetPath().ToString();
			var row = rows.Select(value => value.AsGodotArray()).Single(row => row[1].AsString() == $"Container #{id} ({scope.Name})");
			Check(row[5].AsString().Contains($"Scope path: {path}"), "Container details must include the actual Godot scope path.");
		}
		var plainId = plainContainer.GetDiagnostics().Id;
		var plainRow = rows.Select(value => value.AsGodotArray()).Single(row => row[1].AsString() == $"Container #{plainId}");
		Check(plainRow[5].AsString().Contains("Scope path: none"), "A plain C# container must not borrow a neighboring scope's path.");

		var detachedId = detachedScope.Container.GetDiagnostics().Id;
		var detachedRow = rows.Select(value => value.AsGodotArray())
			.Single(row => row[1].AsString() == $"Container #{detachedId} (Detached)");
		Check(detachedRow[5].AsString().Contains("Scope path: none"), "A detached scope has no absolute scene-tree path and must not borrow one.");

		var oldId = combat.Container.GetDiagnostics().Id;
		var replacement = new InjectraScope { Name = "Combat" };
		combat.Free();
		level.AddChild(replacement);
		var oldPath = inventory.GetPath().ToString();
		inventory.Name = "RenamedInventory";
		Check(inventory.Container.Name == "Inventory", "Renaming a node must preserve its original container name.");
		var refreshedRows = DiagnosticsBridge.CaptureTree(parent.GetTree().Root)[1].AsGodotArray();
		Check(refreshedRows.Select(value => value.AsGodotArray()).Any(row => row[1].AsString() == $"Container #{inventoryId} (RenamedInventory)"),
			"Refreshing must update the scope node name in the container label.");
		var replacementId = replacement.Container.GetDiagnostics().Id;
		Check(refreshedRows.Select(value => value.AsGodotArray()).Any(row => row[1].AsString() == $"Container #{replacementId} (Combat)"),
			"Refresh must discover scopes added after the first capture.");
		Check(!refreshedRows.Select(value => value.AsGodotArray()).Any(row => row[1].AsString() == $"Container #{oldId} (Combat)"),
			"Refresh must drop scopes closed after the first capture.");
		var previewId = preview.Container.GetDiagnostics().Id;
		var previewRow = refreshedRows.Select(value => value.AsGodotArray()).Single(row => row[1].AsString() == $"Container #{previewId} (Preview)");
		Check(previewRow[5].AsString().Contains(preview.GetPath().ToString()), "Refreshing must update descendant paths after a rename.");
		Check(!previewRow[5].AsString().Contains(oldPath), "Refreshing must not keep stale scope paths.");
		detachedScope.Free();
		level.Free();
	}

	private static void PanelShowsDetailsAndClearsWhenStopped(Node parent)
	{
		var builder = new ContainerBuilder();
		builder.RegisterInstance(new ExistingService());
		using var container = builder.Build();
		using var scene = GD.Load<PackedScene>("res://addons/injectra/Diagnostics/DiagnosticsPanel.tscn");
		var panel = scene.Instantiate<DiagnosticsPanel>();
		parent.AddChild(panel);
		var requests = 0;
		panel.RefreshRequested = () => requests++;

		panel.SetActive(true);
		panel.RefreshButton.EmitSignal(Button.SignalName.Pressed);
		Check(requests == 1, "Refresh must send one request, without an automatic polling loop.");
		var legacy = DiagnosticsData.Capture([("Test scope", container)]);
		foreach (var row in legacy[1].AsGodotArray())
			row.AsGodotArray().Resize(6);
		panel.ShowSnapshot(legacy);
		Check(panel.Entries.GetRoot().GetFirstChild().GetFirstChild() is not null, "Older snapshots must still render.");
		panel.ShowSnapshot(DiagnosticsData.Capture([("Test scope", container)]));

		var containerRow = panel.Entries.GetRoot().GetFirstChild();
		var serviceRow = containerRow.GetFirstChild();
		Check(serviceRow.GetText(0) == nameof(ExistingService), "The panel must show registrations from the payload.");
		serviceRow.Select(0);
		Check(panel.Details.Text.Contains("ExistingService"), "Selection must show service details.");
		Check(!panel.Details.Editable, "Details must be read-only.");
		Check(!panel.CopyButton.Disabled && panel.SnapshotText.Length > 0, "A captured snapshot must be available for copying.");
		Check(panel.Entries.GetColumnTitle(0) == panel.ColumnTitles[0], "Scene-authored column titles must be applied.");

		containerRow.Select(0);
		panel.ShowSnapshot(DiagnosticsData.Capture([("Renamed", container)]));
		Check(panel.Entries.GetSelected() == panel.Entries.GetRoot().GetFirstChild() && panel.Details.Text.Contains("Scope path: Renamed"),
			"Renaming a scope must preserve selection and update details.");

		panel.SetActive(false);

		Check(panel.RefreshButton.Disabled && panel.CopyButton.Disabled, "Stopped sessions must disable runtime actions.");
		Check(panel.Entries.GetRoot() is null, "Stopped sessions must discard the previous tree.");
		Check(panel.Details.Text.Length == 0 && panel.SnapshotText.Length == 0, "Stopped sessions must discard previous details and text.");
		panel.Free();
	}

	private static void EmptySnapshotIsHandled(Node parent)
	{
		using var scene = GD.Load<PackedScene>("res://addons/injectra/Diagnostics/DiagnosticsPanel.tscn");
		var panel = scene.Instantiate<DiagnosticsPanel>();
		parent.AddChild(panel);
		panel.SetActive(true);

		panel.ShowSnapshot(DiagnosticsData.Capture([]));

		Check(panel.Status.Text.Contains("No active"), "A running game without scopes must have an explicit empty state.");
		Check(panel.CopyButton.Disabled, "An empty snapshot must not enable copying.");
		panel.Free();
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
			throw new InvalidOperationException(message);
	}

	public sealed class PendingService;
	public sealed class ExistingService;
	public sealed class ChildService;
}
#endif
