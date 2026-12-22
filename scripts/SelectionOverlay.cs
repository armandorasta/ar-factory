using Godot;
using System;
using System.Collections.Generic;

namespace ArFactory;

public partial class SelectionOverlay : Godot.Node2D
{
	private readonly List<Godot.Rect2> m_Rects = [];

	public SelectionOverlay()
	{
		Hide();
	}

	public void SetSelection(IEnumerable<Unit> units)
	{
		m_Rects.Clear();
		foreach (var u in units)
		{
			m_Rects.Add(new Rect2(u.Position, 100f * Vector2.One));
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		foreach (var r in m_Rects)
		{
			DrawRect(r, new Color(1, 1, 0, 0.15f), filled: true);        // soft fill
			DrawRect(r, Colors.Yellow, filled: false, width: 2f);        // outline
		}
	}
}
