using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace ArFactory;

public class SelectionManager
{
	public readonly SelectionPanel SelePan;
	public WorldPanel World => m_Editor.World;

	public Vector2I SelectBeginGL { get; private set; } = new Vector2I(-1, -1);
	public IReadOnlyCollection<Unit> SelectedUnits => m_SelectedUnits.AsReadOnly();

	private readonly LevelEditor m_Editor;
	private readonly List<Unit> m_SelectedUnits = [];

	public SelectionManager(LevelEditor editor)
	{
		this.m_Editor = editor;

		SelePan = SelectionPanel.Instantiate();
		SelePan.SetupAfterReady(editor.World);
	}

	public void BeginRegionSelection()
	{
		Debug.Assert(SelectBeginGL is Vector2I(-1, -1),
			"Called `BeginRegionSelection` more than once");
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
		Debug.Assert(SelectBeginGL is not Vector2I(-1, -1),
			"Called `EndRegionSelection` more than once");
		Debug.PrintVerbose(
			$"Selected area between {SelePan.GL} and {SelePan.GL + SelePan.Dimesions}");

		SyncUnitsWithRegion();
		SelectBeginGL = new Vector2I(-1, -1);
		// SelePan.Hide();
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

	private void SyncUnitsWithRegion()
	{
		m_SelectedUnits.Clear();
		var tl = SelePan.GL;
		var bl = tl + SelePan.Dimesions;
		SelePan.Rects.Clear();
		for (var y = tl.Y; y < bl.Y; ++y)
		{
			for (var x = tl.X; x < bl.X; ++x)
			{
				if (m_Editor.UniMan.GetUnit(new Vector2I(x, y)) is { } u)
				{
					// u.Deconstruct();
					m_SelectedUnits.Add(u);
					SelePan.Rects.Add(new Rect2(u.Position - SelePan.Position, 100f * Vector2.One));
				}
			}
		}
		SelePan.QueueRedraw();
	}
}
