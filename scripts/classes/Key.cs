using Godot;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace ArFactory;

public class Key(UNSlider tgt)
{
	private readonly WeakReference<UNSlider> m_Target = new(tgt);

	public void OnItemLeave(UNSlider parent)
	{
		UNSlider? tgt = null;
		Debug.Assert(m_Target!.TryGetTarget(out tgt));
		tgt.Unlock();
	}

	public void DebugDraw(UNSlider parent)
	{
		Debug.Assert(m_Target is not null);
		UNSlider? tgt = null;
		Debug.Assert(m_Target!.TryGetTarget(out tgt));
		var world = parent.World;
		var cellSize = world.GetCellSize();

		parent.DrawLine(
			0.5f*cellSize, world.GridToPos(tgt.GLocation) - parent.Position + 0.5f*cellSize, Godot.Colors.Pink);
		parent.DrawRect(new Rect2(tgt.Position - parent.Position + 0.4f*cellSize, 0.2f*cellSize), Godot.Colors.Pink);
	}
}
