using System;
using Godot;

namespace ArFactory;

public class Tile : IDestroyable
{
	[Flags]
	private enum WallType : Int32
	{
		Nothing = 0x00,
		Solid   = 0x01,
		Input   = 0x02,
		Output  = 0x04,
	}

	private const int WallFieldWidth = sizeof(WallType) * 8 / 4;
	private const int WallFieldMask = (1 << WallFieldWidth) - 1;


	// Publics
	public Vector2I GLocation => m_GL;
	/// <summary>
	/// This accessor crashes the program in debug mode if the item is null, use <see cref="GetItemMaybeNull"/> if that
	/// behaviour is not desired.
	/// </summary>
	public Item Item
	{
		get
		{
			Debug.Assert(m_Item is not null);
			return m_Item!;
		}	
	}

	/// <summary>
	/// This accessor crashes the program in debug mode if the owner is null, use <see cref="GetOwnerMaybeNull"/> if that
	/// behaviour is not desired.
	/// </summary>
	public ITileOwner Owner
	{
		private set => m_Owner = value;
		get
		{
			Debug.Assert(m_Owner is not null);
			return m_Owner!;
		}
	}

	// Privates
	public ITileOwner? m_Owner;
	private Vector2I m_GL = Vector2I.Zero;
	private Int32 m_WallFlags; // High to low: west -> south -> east -> north.
	private Item? m_Item;
	/// This flag is only set from outside, <see cref="IsReserved"> checks this and the item directly.
	private bool m_bReserved = false;


	#region .Factory Methods

	public static Tile CreateEmpty()
	{
		return new Tile();
	}

	public static Tile CreateSolid()
	{
		return CreateEmpty()
			.SetWall(Direction.North, WallType.Solid)
			.SetWall(Direction.East , WallType.Solid)
			.SetWall(Direction.South, WallType.Solid)
			.SetWall(Direction.West , WallType.Solid);
	}

	#endregion // .Factory Methods


	private Tile()
	{
	}


	#region .Public Methods

	/// <summary>
	/// Use this if the tile is floating, otherwise use <see cref="WorldPanel.MoveTile"/> instead.
	/// </summary>
	public void _SetGLUnsafe(Vector2I gloc) { m_GL = gloc; }

	/// <summary>
	/// Returns true if the item can slide into through the edge facing <paramref name="wallDir"/>.
	/// This function does not check for items in the tile.
	/// </summary>
	/// <param name="wallDir">Direction of the tile edge</param>
	public bool CanItemEnter(Direction wallDir)
	{
		return GetWall(wallDir) is WallType.Nothing or WallType.Input;
	}

	public bool CanItemExit(Direction wallDir)
	{
		return GetWall(wallDir.Invert()) is WallType.Nothing or WallType.Output;
	}

	/// <summary>
	/// Items are not allowed to slide into reserved tiles.<br/>
	/// </summary>
	public bool IsReserved() => m_bReserved || m_Item is not null;

	/// <summary>
	/// Items are not allowed to slide into reserved tiles. <br/>
	/// </summary>
	public virtual void Reserve() { m_bReserved = true; }

	public bool IsOwned() => m_Owner is not null;
	public ITileOwner? GetOwnerMaybeNull() => m_Owner;
	public void GetDisowned()
	{
		if (m_Owner is not null)
		{ 
			var bTakeWayTileSuccess = m_Owner.TakeAwayTile(this);
			Debug.Assert(bTakeWayTileSuccess);
			m_Owner = null;
		}
	}

	public void TranferOwnership(ITileOwner newOwner)
	{
		if (m_Owner is not null)
		{
			var bTakeWayTileSuccess = m_Owner.TakeAwayTile(this);
			Debug.Assert(bTakeWayTileSuccess);
		}

		m_Owner = newOwner;
		var bRecieveTileSuccess = newOwner.RecieveTile(this);
		Debug.Assert(bRecieveTileSuccess);
	}

	/// <summary>
	/// Rotates the unit 90 degrees clockwise.
	/// </summary>
	public void Rotate90()
	{
		// Before: west -> [south -> east -> north].
		// After: [south -> east -> north] -> west.
		// North is what was west, west is what was south...
		m_WallFlags = int.RotateLeft(m_WallFlags, WallFieldWidth);
	}

	/// <summary>
	/// Rotates the unit 270 degrees clockwise or 90 degrees counter-clockwise.
	/// </summary>
	public void Rotate270() 
	{ 
		// Before: [west -> south -> east]  -> north.
		// After : north -> [west  -> south -> east].
		// North is what was east, west is what was north...
		m_WallFlags = int.RotateRight(m_WallFlags, WallFieldWidth);
	}

	/// <summary>
	/// Rotates the unit 180 degrees.
	/// </summary>
	public void Rotate180()
	{
		// Before: [west -> south] -> [east  -> north].
		// After : [east  -> north] -> [west -> south].
		// North is what was south, west is what was east...
		m_WallFlags = int.RotateRight(m_WallFlags, 2*WallFieldWidth);
	}


	#endregion // .Public Methods
	#region .Wall Methods

	public bool IsClear(Direction dir) => GetWall(dir) == WallType.Nothing;
	public bool IsSolid(Direction dir) => GetWall(dir) == WallType.Solid;
	public bool IsInput(Direction dir) => GetWall(dir) == WallType.Input;
	public bool IsOutput(Direction dir) => GetWall(dir) == WallType.Output;

	public Tile ClearWall(Direction dir)
	{
		return SetWall(dir, WallType.Nothing);
	}

	public Tile MakeSolid(Direction dir, bool bOverride = false)
	{
		Debug.Assert(bOverride || GetWall(dir) == WallType.Nothing);
		return SetWall(dir, WallType.Solid);
	}

	public Tile MakeOutput(Direction dir, bool bOverride = false)
	{
		Debug.Assert(bOverride || GetWall(dir) == WallType.Nothing);
		return SetWall(dir, WallType.Output);
	}

	public Tile MakeInput(Direction dir, bool bOverride = false)
	{
		Debug.Assert(bOverride || GetWall(dir) == WallType.Nothing);
		return SetWall(dir, WallType.Input);
	}


	private static int WallDirToShift(Direction dir)
	{
		Debug.Assert(Enum.IsDefined(dir));
		return (int)dir * WallFieldWidth;
	}

	private Tile SetWall(Direction dir, WallType wtype)
	{
		Debug.Assert(Enum.IsDefined(dir));
		var dirShift = WallDirToShift(dir);
		m_WallFlags &= ~(((1 << WallFieldWidth) - 1) << dirShift);
		m_WallFlags |= (int)wtype << dirShift;
		return this;
	}

	private WallType GetWall(Direction dir) 
	{
		Debug.Assert(Enum.IsDefined(dir));
		return (WallType)((m_WallFlags >> WallDirToShift(dir)) & WallFieldMask);
	}
	
	
	#endregion // .Wall Methods
	#region .Item Methods

	public bool HasItem() => m_Item is not null;

	/// <summary>
	/// Does the same thing as the property in release, mandatory in debug if the item might be null.
	/// </summary>
	public Item? GetItemMaybeNull() => m_Item;

	/// <summary>
	/// Only works with extracted tiles in debug, use <see cref="WorldPanel.SpawnItem"/> or
	/// <see cref="WorldPanel.InstallItem"/>.<br/>
	/// </summary>
	public void _SetItemUnsafe(Item newItem, bool bOverride = false)
	{
		Debug.Assert(newItem.GetParent() is null, "Use 'WorldPanel.SpawnItem' or 'WorldPanel.InstallItem'");
		Debug.Assert(!ReferenceEquals(newItem.ParentTile, this), 
			"For now SetItemUnsafe will crash when called twice on the same tile");
		Debug.Assert(bOverride || !HasItem());
		DestroyItem(true);
		m_Item = newItem;
		m_Item._SetParentTileUnsafe(this);
	}

	/// <summary>
	/// Sends the item into oblivion.
	/// </summary>
	/// <returns>
	/// <see langword="true"/> if there was an item and it was destroyed, 
	/// <see langword="false"/> if the tile was empty in the first place.
	/// </returns>
	public void DestroyItem(bool bMaybeNull = false, bool bMaybeMidAnim = false)
	{
		Debug.Assert(bMaybeNull || HasItem());
		Debug.Assert(bMaybeMidAnim || m_Item is null || !m_Item.IsMidAnimation());
		m_Item?.Destroy();
		m_Item = null;
	}

	/// <summary>
	/// Removes the item from the block and returns it, the caller has full ownership of the item.
	/// </summary>
	public Item? ExtractItem(bool bMaybeNull = false)
	{
		Debug.Assert(bMaybeNull || HasItem());
		var extractedIt = m_Item;
		extractedIt?._OnExtractItem();
		m_Item = null; // Has to happen after the above call.
		return extractedIt;
	}


	#endregion // .Item Methods
	#region .Private Methods

	public virtual void DebugDraw(WorldPanel world)
	{
		Debug.Assert(world.DebugDrawEnabled);

		var myPos = world.GridToWorld(GLocation);
		var col = Godot.Colors.DarkGray;

		// I know I can make the following checks faster with some bit arithmatic, but I just don't
		// feel like it.

		// At least one input?
		if (IsInput(Direction.North) || IsInput(Direction.East)  || IsInput(Direction.South) ||
			IsInput(Direction.West))
		{
			col = Godot.Colors.IndianRed;
		}

		// At least one output?
		if (IsOutput(Direction.North) || IsOutput(Direction.East)  || IsOutput(Direction.South) || 
			IsOutput(Direction.West))
		{
			// Has input as well? yellow, otherwise green.
			col = (col == Godot.Colors.IndianRed) ? Godot.Colors.Orange : Godot.Colors.LightGreen;
		}

		// Is completely solid?
		if (IsSolid(Direction.North) && IsSolid(Direction.East)  && IsSolid(Direction.South) &&
			IsSolid(Direction.West))
		{
			col = Godot.Colors.DarkBlue;
		}

		world.DrawRect(new Godot.Rect2(myPos, world.CellWidth * Vector2.One), col);
		for (var i = 0; i < 4; ++i)
		{
			var d = (Direction)i;
			var gdir = d.ToGrid();
			if (!IsInput(d) && !IsOutput(d))
			{
				continue;
			}

			var edgePos = myPos + world.CellWidth * (0.5f * Vector2.One + 0.4f * (Vector2)gdir);
			var myCol = IsInput(d) ? Godot.Colors.DarkRed : Godot.Colors.DarkGreen;

			var myScale = 0.15f;
			if (IsInput(d) && 
				!(world.HasTileOn(GLocation + gdir) && world.GetTileNonNull(GLocation + gdir).IsOutput(d.Invert())))
			{
				myScale *= 0.5f;
				myCol.A = 0.3f;
			}

			// var w = world.CellWidth * myScale;
			// world.DrawRect(new Rect2(edgePos - (0.5f*w * Vector2.One), w*Vector2.One), myCol, false);
			world.DrawCircle(edgePos, 0.5f * world.CellWidth * myScale, myCol, false);
		}
	}

	public override string ToString() 
	{
		var itStr = m_Item != null ? $" with item {m_Item.Value}" : "";
		return $"Tile[{GLocation}]{itStr}";
	}

	/// <summary>
	/// Distances itself from its owner and destorys the item and QueueFree's everything.
	/// </summary>
	public void Destroy()
	{
		GetDisowned();
		DestroyItem(bMaybeMidAnim: true, bMaybeNull: true);
	}

	#endregion // .Private Methods
}

