using System.Security.Principal;
using System.Text;
using Godot;

namespace ArFactory;

public partial class Item : Node2D, IDestroyable
{
	public static Item Instantiate() => SceneManager.ItemScene.Instantiate<Item>();

	public const int MaxValue = 1000;
	public const int MinValue = -MaxValue;
	public const int InvalidValue = MaxValue + 1;

	// Nodes
	public Godot.Sprite2D Sprite => m_Sprite!;
	public Godot.Label CenterLabel => m_CenterLabel!;

	private Godot.Sprite2D? m_Sprite;
	private Godot.Label? m_CenterLabel;


	// Publics
	public int Value => m_Value;
	// Not weak since we will guarantee the tile will outlive its item at all cases.
	public Tile? ParentTile => m_ParentTile;
	/// <summary>
	/// Crashes the program when the tile is floating!
	/// </summary>
	public Vector2I GLocation
	{
		get
		{
			Debug.Assert(m_ParentTile is not null);
			return m_ParentTile!.GLocation;
		}
	}


	// Privates
	private Tile? m_ParentTile;
	private bool m_bDisallowMoveThisTick = false;
	private bool m_bMidAnimation = false;
	private int m_Value;


	public static bool IsValueWithinRange(int val) => MinValue <= val && val <= MaxValue;
	public static int Clamp(int val) => int.Clamp(val, MinValue, MaxValue);


	public override void _Ready()
	{
		m_Sprite = GetNode<Godot.Sprite2D>("CenterContainer/Sprite2D");
		m_CenterLabel = GetNode<Godot.Label>("CenterContainer/Sprite2D/CenterContainer/Label");
	}
	
	public void Setup(WorldPanel world, Vector2I gloc, int val)
	{
		m_ParentTile = world.GetTile(gloc);
		SetValue(val);
		SyncPosWithGrid(world);
		m_Sprite!.ApplyScale(world.CellWidth / 200.0f * Vector2.One);
		m_Sprite.Translate(0.5f * world.CellWidth * Vector2.One);
	}

	/// <summary>
	/// Not mid sliding animation or something.
	/// </summary>
	public bool IsAllowedToMove() => !m_bDisallowMoveThisTick;

	/// <summary>
	/// Items may not be deleted mid-animation. They may only be deleted when this function returns 
	/// false.
	/// </summary>
	public bool IsMidAnimation() => m_bMidAnimation;

	/// <summary>
	/// Clamps the value within range.
	/// </summary>
	public void SetValue(int newVal)
	{
		// Debug.Assert(IsValueWithinRange(newValue));
		m_Value = Clamp(newVal);
		m_CenterLabel!.Text = m_Value.ToString();
	}

	/// <summary>
	/// Should not used directly, use <see cref="WorldPanel.TeleportItem"/> and other similar methods instead.
	/// </summary>
	public void _SetParentTileUnsafe(Tile newParent)
	{
		Debug.Assert(GetParent() is null, "Use 'WorldPanel.SpawnItem' or 'WorldPanel.InstallItem'");
		Debug.Assert(object.ReferenceEquals(newParent.Item, this));
		m_ParentTile = newParent;
	}

	/// <summary>
	/// Use <see cref="Tile.ExtractItem"/> instead.
	/// </summary>
	internal void _OnExtractItem()
	{
		Debug.Assert(m_ParentTile is not null);
		Debug.Assert(m_ParentTile!.HasItem());
		Debug.Assert(object.ReferenceEquals(m_ParentTile.Item, this));
		Debug.Assert(GetParent() is not null);
		GetParent().RemoveChild(this);
		m_ParentTile = null;
	}

	/// <summary>
	/// This function obviously crashes the program if the item is floating.
	/// Syncs it's actual position on the grid with it's grid location.
	/// <b>This function sets the position attribute, so ovoid using it in a loop.</b>
	/// </summary>
	public void SyncPosWithGrid(WorldPanel world)
	{
		Debug.Assert(m_ParentTile is not null);
		Position = world.GridToWorld(m_ParentTile!.GLocation);
	}

	/// <summary>
	/// After calling this, changing the grid-loc of the tile crashes the game, until 
	/// <see cref="ResetMovementFlag"/> is called. Changing the position however is fine.
	/// </summary>
	public void DisallowMovementThisTick()
	{
		m_bDisallowMoveThisTick = true;
	}

	/// <summary>
	/// Items are once again allowed to move this tick, this function is not meant to be called by 
	/// the user.
	/// </summary>
	public void ResetMovementFlag()
	{
		m_bDisallowMoveThisTick = false;
	}

	/// <summary>
	/// True means it's mid-animation, false means otherwise.
	/// </summary>
	public void SetMidAnimationFlag(bool newVal)
	{
		m_bMidAnimation = newVal;
	}

	public override string ToString()
	{
		var bui = new StringBuilder($"Item[{m_Value} ");
		bui.Append(m_ParentTile is null? "(floating)" : $"at {GLocation}");
		if (IsMidAnimation()) bui.Append(", anim");
		if (!IsAllowedToMove()) bui.Append(", stuck");
		return bui.Append(']').ToString();
	}

	/// <summary>
	/// May not be called directly, use <see cref="Tile.DestroyItem"/> instead, this doesn't remove the item from the
	/// world and runs into an undefined state.
	/// </summary>
	public void Destroy()
	{
		QueueFree();
	}
}
