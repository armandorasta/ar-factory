using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ArFactory;

public sealed class CmdIf : Command
{
	public enum CheckType
	{
		NoTile,
		HasTile,
		NoItem,
		HasItem,
		Equal,
		NotEq,
		Greater,
		GreaterEq,
		Less,
		LessEq,
	}

	/// <summary>
	/// Applies a check on a tile, the tile is considered to be left hand side for binary operations.
	/// </summary>
	public static bool Apply(CheckType check, Tile? tl, int rhs)
	{ // Public for testing...
		Debug.Assert(Enum.IsDefined(check));
		return check switch
		{
			CheckType.NoTile    => tl is null,
			CheckType.HasTile   => tl != null,
			CheckType.NoItem    => tl is null || !tl.HasItem(),
			CheckType.HasItem   => tl != null && tl.HasItem(),
			CheckType.Equal     => tl != null && tl.HasItem() && tl.Item.Value == rhs,
			CheckType.NotEq     => tl != null && tl.HasItem() && tl.Item.Value != rhs,
			CheckType.Greater   => tl != null && tl.HasItem() && tl.Item.Value >  rhs,
			CheckType.GreaterEq => tl != null && tl.HasItem() && tl.Item.Value >= rhs,
			CheckType.Less      => tl != null && tl.HasItem() && tl.Item.Value <  rhs,
			CheckType.LessEq    => tl != null && tl.HasItem() && tl.Item.Value <= rhs,
			_ => throw new NotImplementedException()
		};
	}


	public Vector2I GLocation { get; private set; }
	public CheckType Check { get; private set; }
	public int CmpValue { get; private set; }
	public List<List<Command>> TrueBranch { get; private set; }
	public List<List<Command>>? ElseBranch { get; private set; }


	public CmdIf(Vector2I gloc, CheckType check, int cmpVal,
		IEnumerable<IEnumerable<Command>> trueBranch, 
		IEnumerable<IEnumerable<Command>>? elseBranch = null)
		: base(1)
	{
		Debug.Assert(Item.IsValueWithinRange(cmpVal));
		Debug.Assert(trueBranch is not null);

		GLocation = gloc;
		Check = check;
		CmpValue = Item.Clamp(cmpVal);
		TrueBranch = [.. trueBranch.Select(g => g.ToList())];
		ElseBranch = elseBranch is null ? null : [.. elseBranch.Select(g => g.ToList())];
	}

	public CmdIf(Tile tl, CheckType check, int cmpVal, 
		IEnumerable<IEnumerable<Command>> cmdsIfTrue, 
		IEnumerable<IEnumerable<Command>>? cmdsIfFalse = null)
		: this(tl.GLocation, check, cmpVal, cmdsIfTrue, cmdsIfFalse)
	{ }


	protected override void OnTick(Simulator.OnTickMediator ticker)
	{
		var bCondMet = Apply(Check, ticker.World.GetTileOrNull(GLocation), CmpValue);
		if ((bCondMet ? TrueBranch : ElseBranch) is { } winnerBranch)
		{
			ticker.Pender.Pend(winnerBranch);
		}
	}

	public override void ForceFinish()
	{
		
	}

	public override string ToString()
	{
		var condStr = Check switch
		{
			CheckType.NoTile    => $"no tile in {GLocation}",
			CheckType.HasTile   => $"has tile in {GLocation}",
			CheckType.NoItem    => $"no item in {GLocation}",
			CheckType.HasItem   => $"has item in {GLocation}",
			CheckType.Equal     => $"{GLocation} == {CmpValue}",
			CheckType.NotEq     => $"{GLocation} != {CmpValue}",
			CheckType.Greater   => $"{GLocation} >  {CmpValue}",
			CheckType.GreaterEq => $"{GLocation} >= {CmpValue}",
			CheckType.Less      => $"{GLocation} <  {CmpValue}",
			CheckType.LessEq    => $"{GLocation} <= {CmpValue}",
			_ => throw new NotImplementedException(),
		};
		return Utilz.AppendToBaseToString(base.ToString(), $"If[{condStr}]");
	}
}
