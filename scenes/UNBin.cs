using System;
using System.Text.Json;
using Godot;
using ArFactory.Serialization;

namespace ArFactory;

public sealed partial class UNBin : Unit
{
	public const UnitTypeId TypeId = UnitTypeId.Bin;
	public static UNBin Instantiate() => SceneManager.GetUnitScene(TypeId).Instantiate<UNBin>();


	public Tile OnlyTile => GetTileNonNull(Vector2I.Zero);

	public void Setup(WorldPanel world, Vector2I gloc)
	{
		BaseInit(world, TickType.OnDemand, 1, gloc, Vector2I.One, Direction.East);
	}

	public override void PendNewCommands(Simulator.PendProxy pender)
	{
		if (HasPendingCmds())
		{
			PauseThisTick();
			return;
		}

		Tile tl = OnlyTile;
		pender.Pend([
			[ new CmdAwait([tl]) ], 
			[ new CmdKill(tl) ],
		]);
	}

	protected override void BuildTilesAsIfFacingEast()
	{
		// Blackhole that swallows from all directions, might just call it that in the final game.
		AddInput(Vector2I.Zero, Direction.North, true);
		AddInput(Vector2I.Zero, Direction.East);
		AddInput(Vector2I.Zero, Direction.South);
		AddInput(Vector2I.Zero, Direction.West);
	}

	public override string ToString() => Utilz.AppendToBaseToString(base.ToString(), "Bin[]");
}
