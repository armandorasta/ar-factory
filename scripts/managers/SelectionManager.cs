using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace ArFactory;

public class SelectionManager
{
	public readonly LevelEditor Ed;
	public WorldPanel World => Ed.World;
	public readonly SelectionPanel SelePan;
	public readonly SelectionOverlay Overlay;

	public Vector2I SelectBeginGL { get; private set; } = new Vector2I(-1, -1);
	public IReadOnlyCollection<Unit> SelectedUnits => m_SelectedUnits.AsReadOnly();

	private List<Unit> m_SelectedUnits = [];

	public SelectionManager(LevelEditor editor)
	{
		this.Ed = editor;
		Overlay = new(editor.World);

		SelePan = SelectionPanel.Instantiate();
		SelePan.SetupAfterReady(editor.World);
	}

	public void SetHighlightsVisibility(bool bVisible) => Overlay.Visible = bVisible;
	public void ClearHighlights() => Overlay.Clear();
	public void HighlightTile(Vector2I gloc) => Overlay.Add(gloc);

	public void BeginRegionSelection()
	{
		Debug.Assert(SelectBeginGL is Vector2I(-1, -1), "Called `BeginRegionSelection` more than once");

		m_SelectedUnits.Clear();
		SelePan.Show();
		ClearHighlights();

		var mgloc = World.GetMouseGridLocation();
		SelectBeginGL = mgloc;
		// SelePan.ClearSprites();
		SelePan.SetGL(mgloc);
		SelePan.SetDimensions(Vector2I.One);
		SelePan.Show();
		Debug.PrintVerbose($"Selecting from {mgloc}");
	}

	public void EndRegionSelection()
	{
		Debug.Assert(SelectBeginGL is not Vector2I(-1, -1), "Called `EndRegionSelection` more than once");
		Debug.PrintVerbose($"Selected area between {SelePan.GL} and {SelePan.GL + SelePan.Dimesions}");

		SyncUnitsWithRegion();
		SelectBeginGL = new Vector2I(-1, -1);
		SelePan.Hide();
	}

	public void ProcessFrameForRegionSelection(double _)
	{
		var clampedMouseGL = World.Clamp(World.GetMouseGridLocation());
		var tl = SelectBeginGL.Min(clampedMouseGL);
		var br = SelectBeginGL.Max(clampedMouseGL);
		SelePan.SetGL(tl);
		SelePan.SetDimensions(br - tl + Vector2I.One);
	}

	public void BeginDrag()
	{
		// SelePan.ShowSprites();
		// m_DragBeginGL = SeleMan.GL;
		// m_DragOffset = SeleMan.GL - mgloc;
		// Debug.PrintVerbose($"Started dragging at {mgloc}");
		foreach (var u in m_SelectedUnits)
		{
			u.Deconstruct();
		}
	}

	public void ProcessFrameForRegionDrag(double _)
	{
		// var umclampedGL = World.GetMouseGridLocation() + m_DragOffset;
		// var potGL = umclampedGL.Clamp(Vector2I.Zero, World.Dimensions - SeleMan.Dimesions);
		// if (potGL != SeleMan.GL)
		// {
		// 	ValidatePlacement(potGL);
		// 	SeleMan.SetGL(potGL);
		// }
	}

	public void EndDrag()
	{
		// SelePan.HideSprites();
		Debug.PrintVerbose("Stopped dragging");
		foreach (var u in m_SelectedUnits) { u.Construct(); }
		// if (m_bValidPlacement)
		// {
		// 	m_Editor.UndoMan.BeginNewGroup();
		// 	var offset = SeleMan.GL - m_DragBeginGL;
		// 	m_Editor.UndoMan.PushToLastExec(
		// 		new EOUnitMove(m_SelectedUnits.Select(u => (u.GLocation, u.GLocation + offset))));
		// 	m_Editor.UndoMan.EndGroup();
		// }
		// else
		// {
		// 	SeleMan.SetGL(m_DragBeginGL);
		// 	SetValidPlacement(true);
		// }
	}

	public bool IsUnitSelected(Unit u) => m_SelectedUnits.Contains(u);
	public void ClearSelection()
	{
		m_SelectedUnits.Clear();
		SyncHighlights();
	}

	public bool AddUnitToSelection(Unit u)
	{
		var res = AddUnitToSelectionNoSync(u);
		SyncHighlights();
		return res;
	}

	public void FilterSelectedUnits(Func<Unit, bool> pred)
	{
		Debug.Assert(m_SelectedUnits.Count > 0);

		m_SelectedUnits = [.. m_SelectedUnits.Where(pred)];
		SyncHighlights();
	}

	public bool AddUnitToSelectionNoSync(Unit u)
	{
		Debug.Assert(!IsUnitSelected(u));
		if (Ed.CanUnitBeMovedByUser(u, true))
		{
			m_SelectedUnits.Add(u);
			return true;
		}
		else return false;
	}

	private void FitRegion()
	{
		Debug.Assert(m_SelectedUnits.Count > 0);
		var minVec = Vector2I.MaxValue;
		var maxVec = Vector2I.MinValue;
		foreach (var u in m_SelectedUnits)
		{
			minVec = minVec.Min(u.GLocation);
			maxVec = maxVec.Max(u.GLocation);
		}
		SelePan.SetGL(minVec);
		SelePan.SetDimensions(maxVec - minVec + Vector2I.One);
		// SyncHighlights();
	}

	private void SyncHighlights()
	{
		ClearHighlights();
		if (m_SelectedUnits.Count == 0)
		{
			return;
		}

		var minVec = Vector2I.MaxValue;
		foreach (var u in m_SelectedUnits) { minVec = minVec.Min(u.GLocation); }
		Overlay.SetGL(minVec);

		foreach (var u in m_SelectedUnits)
		{
			HighlightTile(u.GLocation - Overlay.GL);
		}
	}

	private void SyncUnitsWithRegion()
	{
		m_SelectedUnits.Clear();
		var tl = SelePan.GL;
		var bl = tl + SelePan.Dimesions;
		for (var y = tl.Y; y < bl.Y; ++y)
		{
			for (var x = tl.X; x < bl.X; ++x)
			{
				if (Ed.UniMan.GetUnit(new Vector2I(x, y)) is { } u)
				{
					AddUnitToSelectionNoSync(u);
				}
			}
		}

		SyncHighlights();
	}
}
