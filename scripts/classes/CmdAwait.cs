using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ArFactory;

/// <summary>
/// Waits for an item to arrive at specific locations, makes sure if it's sliding into the target 
/// tile that the animation is over.
/// </summary>
public sealed class CmdAwait : Command
{
	public Vector2I[] GridLocs { get; private set; }

	public CmdAwait(IEnumerable<Vector2I> glocs) : base(1)
	{
		GridLocs = [.. glocs];
		Debug.Assert(GridLocs.Length > 0);
	}

	public CmdAwait(IEnumerable<Tile> tls) 
		: this(tls.Select(tl => tl.GLocation)) 
	{ }

	protected override void OnTick(Simulator.OnTickMediator ticker)
	{
		var myTiles = GridLocs.Select(ticker.World.GetTileOrNull);
		if (!myTiles.All(tl => tl is not null))
		{
			PauseThisTick();
			return; // Forever and ever...
		}

		if (!myTiles.All(tl => tl!.HasItem() && !tl.Item.IsMidAnimation()))
		{
			PauseThisTick();
			return;
		}

		Debug.Assert(myTiles.All(tl => tl!.Item.IsAllowedToMove()));
	}

	public override string ToString()
	{
		var myStr = (GridLocs.Length > 1) ? $"[{string.Join(", ", GridLocs)}]" : GridLocs[0].ToString();
		return Utilz.AppendToBaseToString(base.ToString(), $"Await[at {myStr}]");
	}
}
