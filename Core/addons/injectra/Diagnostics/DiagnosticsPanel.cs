#nullable enable

#if TOOLS
using System;
using System.Collections.Generic;
using Godot;
using VariantArray = Godot.Collections.Array;

namespace Injectra.Godot.Diagnostics;

/// <summary>Read-only editor view of a snapshot received from the running game.</summary>
[Tool]
public partial class DiagnosticsPanel : VBoxContainer
{
	[Export] public string[] ColumnTitles { get; set; } = [];
	[Export] public int[] MinimumColumnWidths { get; set; } = [];
	[Export] public Tree Entries { get; set; } = null!;
	[Export] public TextEdit Details { get; set; } = null!;
	[Export] public Label Status { get; set; } = null!;
	[Export] public Button RefreshButton { get; set; } = null!;
	[Export] public Button CopyButton { get; set; } = null!;

	private readonly List<(TreeItem Item, string Key)> _items = [];
	private bool _changingCollapse;

	internal Action? RefreshRequested { get; set; }
	internal string SnapshotText { get; private set; } = "";

	public override void _Ready()
	{
		for (var i = 0; i < Math.Min(Entries.Columns, ColumnTitles.Length); i++)
			Entries.SetColumnTitle(i, ColumnTitles[i]);
		for (var i = 0; i < Math.Min(Entries.Columns, MinimumColumnWidths.Length); i++)
			Entries.SetColumnCustomMinimumWidth(i, MinimumColumnWidths[i]);
	}

	internal void SessionStarted() => SetActive(true);
	internal void SessionStopped() => SetActive(false);

	internal void SetActive(bool active)
	{
		RefreshButton.Disabled = !active;
		CopyButton.Disabled = true;
		SnapshotText = "";
		_items.Clear();
		Entries.Clear();
		Details.Text = "";
		Status.Text = active ? "Game connected. Press Refresh to inspect live containers." : "Run the project from the editor to inspect Injectra.";
	}

	public void RequestRefresh()
	{
		Status.Text = "Waiting for runtime snapshot. If execution is paused, resume the game.";
		RefreshRequested?.Invoke();
	}

	internal void ShowSnapshot(VariantArray data)
	{
		SnapshotText = data[0].AsString();
		var rows = data[1].AsGodotArray();
		var expanded = new HashSet<string>();
		var selected = Entries.GetSelected();
		string? selectedKey = null;
		foreach (var (item, key) in _items)
		{
			if (!item.Collapsed)
				expanded.Add(key);
			if (item == selected)
				selectedKey = key;
		}

		_items.Clear();
		Entries.Clear();
		Details.Text = "";
		var root = Entries.CreateItem();
		var occurrences = new Dictionary<string, int>();
		_changingCollapse = true;
		try
		{
			foreach (var value in rows)
			{
				var row = value.AsGodotArray();
				var parent = row[0].AsInt32();
				var item = Entries.CreateItem(parent < 0 ? root : _items[parent].Item);
				// Games started before an editor reload may still send six-column rows.
				var key = row.Count > 6 ? row[6].AsString() : row[5].AsString();
				if (parent >= 0 && !key.StartsWith("container:", StringComparison.Ordinal))
					key = $"{_items[parent].Key}/{key}";
				// A constructor can request the same contract more than once.
				var index = occurrences.GetValueOrDefault(key);
				occurrences[key] = index + 1;
				if (index > 0)
					key += $"#{index}";
				for (var column = 0; column < 4; column++)
				{
					var text = row[column + 1].AsString();
					item.SetText(column, text);
					item.SetTooltipText(column, text);
				}
				item.SetMetadata(0, row[5]);
				item.DisableFolding = parent < 0;
				item.Collapsed = parent >= 0 && !expanded.Contains(key);
				_items.Add((item, key));
				if (key == selectedKey)
					item.Select(0);
			}
		}
		finally
		{
			_changingCollapse = false;
		}

		CopyButton.Disabled = rows.Count == 0;
		Status.Text = rows.Count == 0 ? "No active Injectra root scopes found." : $"Snapshot captured · {rows.Count} rows. Select a row for details. Refresh to update.";
	}

	public void UpdateCollapse(TreeItem item)
	{
		if (_changingCollapse)
			return;
		if (Input.IsKeyPressed(Key.Ctrl))
			SetBranchCollapsed(item, true);
		else if (Input.IsKeyPressed(Key.Shift))
			SetBranchCollapsed(item, false);
	}

	internal void SetBranchCollapsed(TreeItem item, bool collapsed)
	{
		_changingCollapse = true;
		try
		{
			item.SetCollapsedRecursive(collapsed);
			if (item.DisableFolding)
				item.Collapsed = false;
		}
		finally
		{
			_changingCollapse = false;
		}
	}

	public void UpdateSelection() => Details.Text = Entries.GetSelected()?.GetMetadata(0).AsString() ?? "";

	public void CopySnapshot() => DisplayServer.ClipboardSet(SnapshotText);
}
#endif
