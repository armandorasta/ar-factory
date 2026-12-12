using Godot;
using System;

namespace ArFactory;

public partial class SelectionPanel : Godot.Panel
{
	public WorldPanel World { get; private set; } = null!;

	public Vector2I GL
	{
		get => World.PosToGrid(Position);
		set => Position = World.GridToPos(value);
	}

	public Vector2I Dimesions
	{
		get => World.PosToGrid(Size);
		set => Size = World.GridToPos(value);
	}

	[Godot.Export] public Godot.Color NormalColor = Colors.Green;
	[Godot.Export] public Godot.Color ErrorColor = Colors.Red;

	public void SetupAfterReady(WorldPanel world)
	{
		Debug.Assert(World is null, $"Called {nameof(SetupAfterReady)} more than once");
		World = world;
	}
}
