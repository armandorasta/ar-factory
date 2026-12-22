using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ArFactory;

public partial class SelectionPanel : Godot.Panel
{
	public static SelectionPanel Instantiate() =>
		SceneManager.SelectionPanelScene.Instantiate<SelectionPanel>();


	public WorldPanel World { get; private set; } = null!;

	[Godot.Export] public Godot.Color NormalColor { get; set; } = Godot.Colors.DarkCyan;
	[Godot.Export] public Godot.Color ErrorColor { get; set; } = Godot.Colors.DarkRed;
	public Vector2I GL { get; private set; } = Vector2I.Zero;
	public Vector2I Dimesions { get; private set; } = Vector2I.Zero;
	public readonly List<Godot.Rect2> Rects = [];

	private readonly List<Sprite2D> m_Sprites = [];

	public override void _Draw()
	{
		foreach (var r in Rects)
		{
			DrawRect(r, new Color(1, 1, 0, 0.5f), filled: true);
			DrawRect(r, Colors.Yellow, filled: false, width: 2f);
		}
	}

	public void SetupAfterReady(WorldPanel world)
	{
		World = world;
		World.AddChild(this);

		MouseFilter = MouseFilterEnum.Ignore;
		TopLevel = true;
		Modulate = Modulate with { A = 0.3f };

		Hide();
	}

	public void ShowSprites() { foreach (var sp in m_Sprites) { sp.Show(); } }
	public void HideSprites() { foreach (var sp in m_Sprites) { sp.Hide(); } }
	public Rect2I GetGridRect() => new(GL, Dimesions);
	public Rect2 GetWorldRect() => new(GridToWorld(GL), World.GridSizeToPixel(Dimesions));

	public bool IsWithin(Vector2I gloc) => GetGridRect().HasPoint(gloc);
	public bool IsWithin(Vector2 pos) => GetWorldRect().HasPoint(pos);
	public Vector2 GridToWorld(Vector2I gloc) => World.GridToWorld(gloc + GL);
	public Vector2I WorldToGrid(Vector2 worldPos) => World.WorldToGrid(worldPos + World.GridToWorld(GL));
	public int GridToIndex(Vector2I gloc) => gloc.Y * Dimesions.X + gloc.X;
	public Vector2I IndexToGrid(int index) => new(index % Dimesions.X, index / Dimesions.X);

	public void SetGL(Vector2I gloc)
	{
		var potGL = gloc.Clamp(Vector2I.Zero, World.Dimensions - Dimesions);
		if (true || potGL != GL)
		{
			GL = potGL;
			Position = World.GridToWorld(GL);
		}
	}

	// SetBottomRight is just gonna complicate things, so I am not gonna add it.

	public void SetDimensions(Vector2I newDims)
	{
		Debug.Assert(m_Sprites.Count is 0 || m_Sprites[0].Texture is null);
		var potDims = newDims.Clamp(Vector2I.Zero, World.Dimensions);
		if (potDims == Dimesions)
		{
			return;
		}

		Dimesions = potDims;
		var capacity = Dimesions.X * Dimesions.Y;
		m_Sprites.EnsureCapacity(capacity);
		Size = World.GridSizeToPixel(Dimesions);
		for (var i = m_Sprites.Count; i < capacity; ++i)
		{
			var newSp = new Godot.Sprite2D();
			AddChild(newSp);
			m_Sprites.Add(newSp);
		}
	}

	public void SetColorBasedOnValidity(bool bValid)
	{
		var styleBox = GetStyleBox();
		styleBox.BgColor = bValid ? NormalColor : ErrorColor;
	}

	public void ClearSprites()
	{
		foreach (var sp in m_Sprites) { sp.Texture = null; }
	}

	public void AddSprite(Vector2I relGL, Sprite2D usp)
	{
		var sp = m_Sprites[GridToIndex(relGL)];
		sp.Texture = usp.Texture;
		sp.Scale = usp.Scale;
		sp.Rotation = usp.Rotation;
		sp.Position = GridToWorld(relGL - GL) + 0.5f * World.CellSize;
	}

	private StyleBoxFlat GetStyleBox() => (StyleBoxFlat)GetThemeStylebox("panel");
}
