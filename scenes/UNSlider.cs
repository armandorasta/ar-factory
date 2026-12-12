using Godot;

namespace ArFactory;

public sealed partial class UNSlider : Unit
{
	public const UnitTypeId TypeId = UnitTypeId.Slider;
	public static UNSlider Instantiate() => SceneManager.GetUnitScene(TypeId).Instantiate<UNSlider>();

	public Tile OnlyTile => GetTileNonNull(Vector2I.Zero);

	public void Setup(WorldPanel world, Vector2I gloc, int workRate, Direction dir)
	{
		BaseInit(world, TickType.Steady, workRate, gloc, Vector2I.One, dir, true);
	}

	protected override void BuildTilesAsIfFacingEast()
	{
		AddOutput(Vector2I.Zero, Direction.East);
		AddInput(Vector2I.Zero, Direction.North);
		AddInput(Vector2I.Zero, Direction.West);
		AddInput(Vector2I.Zero, Direction.South);
	}

	public override void PendNewCommands(Simulator.PendProxy pender)
	{
		if (HasPendingCmds() && !AllCmdsAreEndingSlidingCmds())
		{
			PauseThisTick();
			return;
		}

		var otl = OnlyTile;
		// We have to do it manually like this, this way the slider is synced with the clock at all times.
		// I could also just add a third type, but I learned the hard way that simple is always the way to go.
		if (otl.HasItem())
		{
			pender.Pend([ [new CmdSlide(otl, Dir)] ]);
			InvokeEventCommandsPended(pender);
		}
	}

	public override bool CanFaceDir(Direction dir) => true;

	public override string ToString() => Utilz.ReplaceBaseNameInToString(base.ToString(), "Slider");
}