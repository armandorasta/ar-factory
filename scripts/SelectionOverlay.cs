using Godot;
using System;
using System.Collections.Generic;

namespace ArFactory;

public partial class SelectionOverlay : Godot.Node2D
{
	public readonly WorldPanel World;
	public Vector2I GL { get; private set; } = Vector2I.Zero;
	public Godot.Color NormalColor { get; set; } = Godot.Colors.DarkCyan;
	public Godot.Color ErrorColor { get; set; } = Godot.Colors.DarkRed;

	private readonly List<Vector2I> m_GLs = [];
	private Color m_CurrColor;

	public SelectionOverlay(WorldPanel world)
	{
		World = world;
		World.AddChild(this);
		Hide();
	}

	public override void _Draw()
	{
		foreach (var v in m_GLs)
		{
			var r = new Rect2(World.GridToWorld(v), World.CellSize);
			DrawRect(r, new Color(1, 1, 0, 0.5f), filled: true);
			DrawRect(r, Colors.Yellow, filled: false, width: 2f);
		}
	}

	public void SetGL(Vector2I gloc)
	{
		var potGL = gloc.Clamp(Vector2I.Zero, World.Dimensions);
		if (true || potGL != GL)
		{
			GL = potGL;
			Position = World.GridToWorld(GL);
		}
	}

	public void Clear() => m_GLs.Clear();
	public void Add(Vector2I gloc)
	{
		Debug.Assert(!m_GLs.Contains(gloc));
		m_GLs.Add(gloc);
		QueueRedraw();
	}

	public void SetColor(Godot.Color col) => m_CurrColor = col;

	public void SetColorBasedOnValidity(bool bValid) => SetColor(bValid ? NormalColor : ErrorColor);
}
