using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArFactory.Serialization;
using Godot;

namespace ArFactory;

public enum UnitTypeId
{
	Invalid  = 0,
	Bin      = 1,
	Branch   = 2,
	Cloner   = 3,
	Combiner = 4,
	Demander = 5,
	Platform = 6,
	Slider   = 7,
	Supplier = 8,
	Updater  = 9,
}

public class UnitManager : IDestroyable
{
	#region .Scenes
	public static readonly Godot.PackedScene UNSupplierScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNSupplier>());
	public static readonly Godot.PackedScene UNSliderScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNSlider>());
	public static readonly Godot.PackedScene UNUpdaterScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNUpdater>());
	public static readonly Godot.PackedScene UNBinScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNBin>());
	public static readonly Godot.PackedScene UNDemanderScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNDemander>());
	public static readonly Godot.PackedScene UNCombinerScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNCombiner>());
	public static readonly Godot.PackedScene UNClonerScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNCloner>());
	public static readonly Godot.PackedScene UNBranchScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNBranch>());
	public static readonly Godot.PackedScene UNPlatformScene = 
		GD.Load<Godot.PackedScene>(GetUnitScenePath<UNPlatform>());

	public static readonly Godot.PackedScene UNTeleInputScene = GD.Load<Godot.PackedScene>("res://scenes/UNTeleInput.tscn");
	public static readonly Godot.PackedScene UNTeleOutputScene = GD.Load<Godot.PackedScene>("res://scenes/UNTeleOutput.tscn");
	#endregion // .Scenes
	#region .Resource Stuff
	
	public static UnitTypeId UnitTypeToId<TUnit>() where TUnit : Unit => UnitTypeToId(typeof(TUnit));
	public static UnitTypeId UnitTypeToId(Type tu)
	{
		Debug.Assert(tu.IsAssignableTo(typeof(Unit)));
		if (tu == typeof(UNSlider))   return UnitTypeId.Slider;
		if (tu == typeof(UNUpdater))  return UnitTypeId.Updater;
		if (tu == typeof(UNBranch))   return UnitTypeId.Branch;
		if (tu == typeof(UNCloner))   return UnitTypeId.Cloner;
		if (tu == typeof(UNCombiner)) return UnitTypeId.Combiner;
		if (tu == typeof(UNBin))      return UnitTypeId.Bin;
		if (tu == typeof(UNDemander)) return UnitTypeId.Demander;
		if (tu == typeof(UNSupplier)) return UnitTypeId.Supplier;
		if (tu == typeof(UNPlatform)) return UnitTypeId.Platform;
		else throw new NotImplementedException();
	}

	public static string GetUnitScenePath<TUnit>() where TUnit : Unit => GetUnitInfo<TUnit>().ScenePath;
	public static string GetUnitSpritePath<TUnit>() where TUnit : Unit => GetUnitInfo<TUnit>().SpritePath;

	private static UnitDef GetUnitInfo<TUnit>() where TUnit : Unit
	{
		return UnitTypeToId<TUnit>() switch
		{
			UnitTypeId.Bin => new(
				ScenePath:  "uid://cd2tfygwms3sj", 
				SpritePath: "uid://bet3fwwk1rtv0"),
			UnitTypeId.Branch => new(
				ScenePath:  "uid://clavmrbij5nx3", 
				SpritePath: "uid://c3msqm21kifbu"),
			UnitTypeId.Cloner => new(
				ScenePath:  "uid://br8ke48d0qnr6", 
				SpritePath: "uid://5sx6s3h31nch"),
			UnitTypeId.Combiner => new(
				ScenePath:  "uid://11uh28tktvc1", 
				SpritePath: "uid://qxafac5nyuxe"),
			UnitTypeId.Demander => new(
				ScenePath:  "uid://bphindl43xahl", 
				SpritePath: "uid://cx16bnx8m4co"),
			UnitTypeId.Platform => new(
				ScenePath:  "uid://bqqdrsmg1jayh", 
				SpritePath: ""),
			UnitTypeId.Slider => new(
				ScenePath:  "uid://knx24ed2y4xy", 
				SpritePath: "uid://b34och1pif20w"),
			UnitTypeId.Supplier => new(
				ScenePath:  "uid://dmn4mwly6oqh5", 
				SpritePath: "uid://bo8wn87npegaj"),
			UnitTypeId.Updater => new(
				ScenePath:  "uid://cuiklwu3pepi8", 
				SpritePath: "uid://c8uuervigh84k"),
			UnitTypeId.Invalid => throw new 
				InvalidProgramException("Forgot to add `Id` for one of the children of `Unit`"),
			_ => throw new NotImplementedException(),
		};
	}

	private readonly record struct UnitDef(string ScenePath, string SpritePath);

	#endregion .Resource Stuff


	public WorldPanel World { get; private init; }

	private readonly List<Unit> m_Units = [];
	private readonly Dictionary<Unit, UnitExtension> m_Extensions = [];

	public UnitManager(WorldPanel world)
	{
		this.World = world;
		World.Clearing += Clear;
		World.DimensionsChanged += OnWorld_DimensionsChanged;
	}


	public IEnumerable<Unit> GetUnitsIter() => m_Units;

	/// <summary>
	/// Returns the whichever unit that <paramref name="gloc"/> lands on. Disgards floating status.
	/// </summary>
	public Unit? GetUnit(Vector2I gloc)
	{
		foreach (var u in m_Units)
		{
			if (u.IsWithin(gloc))
			{
				return u;
			}
		}
		return null;
	}

	public TUnit? GetUnit<TUnit>(Vector2I gloc) where TUnit : Unit => GetUnit(gloc) as TUnit;

	/// <summary>
	/// This adds the unit to the tree, so only call the setup function after this one.
	/// </summary>
	private void AddUnit(Unit newUnit)
	{
		m_Units.Add(newUnit);
		World.AddChild(newUnit);
	}

	public void DeleteUnit(Unit u)
	{
		World.RemoveChild(u);
		u.Destroy();
		m_Units.Remove(u);
	}

	public void Reset()
	{
		foreach (var u in m_Units)
		{
			u.Reset();
		}
	}

	public void Clear()
	{
		for (var i = m_Units.Count - 1; i >= 0; --i)
		{
			DeleteUnit(m_Units[i]);
		}
	}

	public void Destroy()
	{
		Clear();
	}

	
	#region .Extension Interface

	public void AttachExtension(UnitExtension ext)
	{
		Debug.Assert(!m_Extensions.ContainsKey(ext.Parent));
		Debug.Assert(!m_Extensions.ContainsValue(ext));
		m_Extensions.Add(ext.Parent, ext);
		ext.Parent.Destoryed += () => { OnExtensionParent_Destoryed(ext); };
	}

	public UnitExtension? GetExtension(Unit parentUnit)
	{
		return m_Extensions.TryGetValue(parentUnit, out var ext) ? ext : null;
	}

	public bool HasExtension(Unit u) => GetExtension(u) is not null;

	public void DetachExtensionFrom(Unit parentUnit)
	{
		if (GetExtension(parentUnit) is { } ext)
		{
			ext.OnReset();
			m_Extensions.Remove(parentUnit);
		}
	}

	#endregion // .Extension Interface
	#region .Event Handlers

	public void OnWorld_DimensionsChanged(Vector2I newDims)
	{
		var worldFutureRect = new Rect2I(Vector2I.Zero, newDims);
		for (var i = m_Units.Count - 1; i >= 0; --i)
		{
			var u = m_Units[i];
			if (!worldFutureRect.Encloses(u.GetGridRect()))
			{
				DeleteUnit(u);
			}
		}
	}

	public void OnExtensionParent_Destoryed(UnitExtension ext)
	{
		// Debug.Assert(m_Extensions.ContainsKey(ext.Parent));
		// Debug.AssertRefEq(m_Extensions[ext.Parent], ext);
		m_Extensions.Remove(ext.Parent);
	}

	#endregion // .Event Handlers
	#region .Placement Functions

	[Conditional("DEBUG")]
	private void PlaceSomeUnits()
	{
		PlaceSupplier(new Vector2I(1, 7), Direction.East, 3, [1, 2, 3, 4, 5, 6]);
		PlaceSlider(new Vector2I(2, 7), Direction.East);
		PlaceSlider(new Vector2I(3, 7), Direction.North);
		PlaceSlider(new Vector2I(3, 6), Direction.East);
		PlaceSlider(new Vector2I(4, 6), Direction.East);
		PlaceSlider(new Vector2I(5, 6), Direction.East);
		PlaceBranch(new Vector2I(6, 6), Direction.East, 2, CmdIf.CheckType.Greater, 100);
		PlaceSlider(new Vector2I(7, 6), Direction.East);
		PlaceBin(new Vector2I(8, 6));
		PlaceSlider(new Vector2I(7, 7), Direction.South);
		PlaceSlider(new Vector2I(7, 8), Direction.South);
		PlaceSlider(new Vector2I(7, 9), Direction.West);
		PlaceUpdater(new Vector2I(6, 9), Direction.West, 2, UNUpdater.UpdateType.Double);
		PlaceSlider(new Vector2I(5, 9), Direction.North);
		PlaceSlider(new Vector2I(5, 8), Direction.North);
		PlaceSlider(new Vector2I(5, 7), Direction.North);
	}

	public UNInjector PlaceInjector()
	{
		var injy = new UNInjector();
		AddUnit(injy);
		injy.Setup(World);
		return injy;
	}

	public UNSupplier PlaceSupplier(Vector2I gloc, Direction dir, int rate, IEnumerable<int> seq)
	{
		var suppy = UNSupplierScene.Instantiate<UNSupplier>();
		AddUnit(suppy);
		suppy.Setup(World, gloc, rate, dir, seq);
		return suppy;
	}

	public UNSlider PlaceSlider(Vector2I gloc, Direction dir, int rate = 1)
	{
		var slidy = UNSliderScene.Instantiate<UNSlider>();
		AddUnit(slidy);
		slidy.Setup(World, gloc, rate, dir);
		return slidy;
	}

	public UNUpdater PlaceUpdater(Vector2I gloc, Direction dir, int rate, UNUpdater.UpdateType UpT)
	{
		var updater = UNUpdaterScene.Instantiate<UNUpdater>();
		AddUnit(updater);
		updater.Setup(World, gloc, rate, dir, UpT);
		return updater;
	}

	public UNBin PlaceBin(Vector2I gloc)
	{
		var bin = UNBinScene.Instantiate<UNBin>();
		AddUnit(bin);
		bin.Setup(World, gloc);
		return bin;
	}

	public UNBranch PlaceBranch(Vector2I gloc, Direction dir, int rate, CmdIf.CheckType check, int value)
	{
		var bra = UNBranchScene.Instantiate<UNBranch>();
		AddUnit(bra);
		bra.Setup(World, gloc, dir, rate, check, value);
		return bra;
	}

	public UNDemander PlaceDemander(Vector2I gloc, Direction dir, IEnumerable<int> seq)
	{
		var dem = UNDemanderScene.Instantiate<UNDemander>();
		AddUnit(dem);
		dem.Setup(World, gloc, dir, seq);
		return dem;
	}

	public UNCombiner PlaceCombiner(Vector2I gloc, Direction dir, int rate, BinaryOperation op)
	{
		var com = UNCombinerScene.Instantiate<UNCombiner>();
		AddUnit(com);
		com.Setup(World, gloc, dir, rate, op);
		return com;
	}

	public UNCloner PlaceCloner(Vector2I gloc, Direction dir, int rate)
	{
		var cloner = UNClonerScene.Instantiate<UNCloner>();
		AddUnit(cloner);
		cloner.Setup(World, gloc, dir, rate);
		return cloner;
	}

	public UNTeleInput PlaceTeleInput(Vector2I gloc, Direction dir, int rate)
	{
		var teleIn = UNTeleInputScene.Instantiate<UNTeleInput>();
		AddUnit(teleIn);
		teleIn.Setup(World, gloc, rate, dir);
		return teleIn;
	}

	public UNTeleOutput PlaceTeleOutput(Vector2I gloc, Direction dir, int delay)
	{
		var teleIn = UNTeleOutputScene.Instantiate<UNTeleOutput>();
		AddUnit(teleIn);
		teleIn.Setup(World, gloc, dir, delay);
		return teleIn;
	}

	public UNPlatform PlacePlatform(Vector2I gloc)
	{
		var plat = UNPlatformScene.Instantiate<UNPlatform>();
		AddUnit(plat);
		plat.Setup(World, gloc);
		return plat;
	}

	#endregion // Placement Functions
	#region .Serialization

	private struct UnitManagerSerializationData(int unitCount, int extCount)
	{
		[JsonInclude] public List<TypeAndElem> Units = new(unitCount);
		[JsonInclude] public List<TypeAndElem> Extensions = new(extCount);
	}

	private struct TypeAndElem
	{
		[JsonInclude] public string TypeName;
		[JsonInclude] public JsonElement Elem;
	}

	public JsonElement SerializeToElement()
	{
		var data = new UnitManagerSerializationData(m_Units.Count, m_Extensions.Count);
		foreach (var u in m_Units)
		{
			data.Units.Add(new TypeAndElem
			{
				TypeName = u.GetType().Name,
				Elem = Serializer.SerializeUnitToElement(u),
			});
		}
		foreach (var ext in m_Extensions.Values)
		{
			data.Extensions.Add(new TypeAndElem
			{
				TypeName = ext.GetType().Name,
				Elem = Serializer.SerializeUnitExtensionToElement(ext),
			});
		}

		return Serializer.SerializeToElement(data);
	}

	public void Deserialize(JsonElement elem)
	{
		var data = Serializer.Deserialize<UnitManagerSerializationData>(elem);
		Debug.AssertNotNull(data);
		foreach (var su in data!.Units)
		{
			Serializer.DeserializeUnit(su.TypeName, su.Elem, this);
		}
		foreach (var sext in data.Extensions)
		{
			Serializer.DeserializeUnitExtension(sext.TypeName, sext.Elem, this);
		}
	}

	#endregion //  .Serialization
	#region .Inner Classes

	#region .Exstensions

	public abstract class UnitExtension
	{
		public readonly Unit Parent;
		public UnitExtension(Unit parentUnit)
		{
			this.Parent = parentUnit;

			parentUnit.RedrawingSelf += OnDraw;
			parentUnit.Destoryed += OnDestroy;
			parentUnit.RecievedSignal += OnSignal;
			parentUnit.DidAReset += OnReset;
			parentUnit.CommandsPended += OnCommandsPended;
		}

		public virtual void OnDestroy()
		{
		}

		public abstract void OnDraw();
		public abstract void OnSignal();

		/// <summary>
		/// Called after the parent unit is finish pending new commands, the unit will have to wait for every signal
		/// one of these to finish before the next round of pending, this function is called after every round.
		/// </summary>
		public virtual void OnCommandsPended(Simulator.PendProxy pender) { }
		public virtual void OnReset() { }

		public abstract JsonElement SerializeToElement();
		protected virtual T SerializeBaseInto<T>() where T : UnitExtensionSerializationData, new()
		{
			return new() { ParentGL = Parent.GLocation };
		}
	}

	public class UERuntimeLock(Unit parentUnit) : UnitExtension(parentUnit)
	{
		private int m_InitState = -1;

		public override void OnDraw()
		{
			var cellSize = Parent.World.GetCellSize();
			Parent.DrawRect(new Rect2(cellSize*0.4f, 0.2f*cellSize), Godot.Colors.Pink);
		}

		public override void OnCommandsPended(Simulator.PendProxy _)
		{
			if (m_InitState == -1)
			{
				m_InitState = Parent.IsLocked() ? 1 : 0;
			}
			Parent.Lock();
		}

		public override void OnSignal()
		{
			if (m_InitState == -1)
			{
				m_InitState = Parent.IsLocked() ? 1 : 0;
			}
			Parent.ToggleLock();
		}

		public override void OnReset()
		{
			if (m_InitState == 0)
			{
				Parent.Unlock();
			}
			else
			{
				Parent.Lock();
			}
			m_InitState = -1;
		}

		public override JsonElement SerializeToElement()
			=> Serializer.SerializeToElement(SerializeBaseInto<UERuntimeLockSerializationData>());
	}

	public class UEDirectionToggle(Unit parentUnit, UEDirectionToggle.Kind tt) : UnitExtension(parentUnit)
	{
		public enum Kind
		{
			Clockwise,
			CounterClockwise,
			Flipper,
		}

		private readonly Kind m_TT = tt;
		private bool m_bIsToggled = false;


		public override void OnDraw()
		{
			var cellSize = Parent.World.GetCellSize();
			var dirVec = m_TT switch
			{
				Kind.CounterClockwise => m_bIsToggled ? Parent.Dir.Rotate90().ToGrid() : Parent.Dir.Rotate270().ToGrid(),
				Kind.Clockwise => m_bIsToggled ? Parent.Dir.Rotate270().ToGrid() : Parent.Dir.Rotate90().ToGrid(),
				Kind.Flipper => Parent.Dir.Invert().ToGrid(),
				_ => throw new NotImplementedException(),
			};
			Parent.DrawLine(0.5f*cellSize, 0.5f*cellSize + 0.4f*Parent.World.CellWidth*(Vector2)dirVec,
				Godot.Colors.Pink, 5.0f);
		}

		public override void OnReset()
		{
			if (m_bIsToggled)
			{
				ToggleParentDir();
			}
		}

		private void ToggleParentDir()
		{
			switch (m_TT) {
			case Kind.CounterClockwise:
				if (m_bIsToggled)
				{
					Parent.Rotate90();
				}
				else
				{
					Parent.Rotate270();
				}
				break;
			
			case Kind.Clockwise:
				if (m_bIsToggled)
				{
					Parent.Rotate270();
				}
				else
				{
					Parent.Rotate90();
				}
				break;
			
			case Kind.Flipper:
				Parent.Rotate180();
				break;

			default:
				throw new NotImplementedException();
			}
			
			m_bIsToggled ^= true;
		}

		public override void OnSignal()
		{
			ToggleParentDir();
			Parent.CancelPendingCmds();
		}

		public override JsonElement SerializeToElement()
		{
			var data = SerializeBaseInto<UEDirectionToggleSerializationData>();
			data.Kind = m_TT;
			return Serializer.SerializeToElement(data);
		}

	}

	public class UEConnector(Unit parentUnit, Unit other) : UnitExtension(parentUnit)
	{
		private readonly WeakReference<Unit> m_Partner = new(other);

		public override void OnDraw()
		{
			Debug.AssertNotNull(m_Partner);
			if (m_Partner.TryGetTarget(out var ptner) && GodotObject.IsInstanceValid(ptner))
			{
				var cellSize = Parent.World.GetCellSize();
				Parent.DrawLine(0.5f*cellSize, ptner!.Position - Parent.Position + 0.5f*cellSize, Godot.Colors.Pink);
			}
		}

		public override void OnCommandsPended(Simulator.PendProxy _)
		{
			if (m_Partner.TryGetTarget(out var ptner) && GodotObject.IsInstanceValid(ptner))
			{
				ptner.HandleSignal();
			}
		}

		public override void OnSignal()
		{
		}

		// We are gonna assume this is a valid link always...		
		public override JsonElement SerializeToElement()
		{
			Debug.AssertNotNull(m_Partner);
			var res = m_Partner.TryGetTarget(out var ptner);
			Debug.Assert(res);
			Debug.Assert(GodotObject.IsInstanceValid(ptner));

			var data = SerializeBaseInto<UEConnectorSerializationData>();
			data.PartnerGL = ptner.GLocation;
			return Serializer.SerializeToElement(data);
		}
	}

	public class UETeleporter : UnitExtension
	{
		public const int MaxDelay = 100;

		public UNSlider Input => (Parent as UNSlider)!;
		public readonly int Delay;

		private readonly WeakReference<UNSlider> m_OutputRef;
		private int m_Count = 0;

		public UETeleporter(UNSlider inputSlider, UNSlider outputSlider, int delay) : base(inputSlider)
		{
			Debug.Assert(delay is >= 0 and <= MaxDelay);
			Delay = delay;
			m_OutputRef = new(outputSlider);
		}


		public override void OnDraw()
		{
			Debug.AssertNotNull(m_OutputRef);
			if (m_OutputRef.TryGetTarget(out var ptner) && GodotObject.IsInstanceValid(ptner))
			{
				var cellSize = Parent.World.GetCellSize();
				Parent.DrawLine(0.5f*cellSize, ptner!.Position - Parent.Position + 0.5f*cellSize, Godot.Colors.Cyan);
			}
		}

		public override void OnSignal()
		{
		}

		public override void OnCommandsPended(Simulator.PendProxy pender)
		{
			Debug.AssertNotNull(m_OutputRef);
			var res = m_OutputRef.TryGetTarget(out var output);
			// We are gonna assume there will always be an output.
			// This kinda defeats the purpose of making it a weak ref tho xd.
			Debug.Assert(res);
			Debug.Assert(GodotObject.IsInstanceValid(output));

			Parent.CancelPendingCmds();
			if (m_Count < Delay)
			{
				m_Count += 1;
				return;
			}

			m_Count = 0;
			pender.Pend([
				[ new CmdVacate([output.OnlyTile]) ],
				[ new CmdTeleport(Input.OnlyTile, output.OnlyTile) ],
			]);
		}

		public override JsonElement SerializeToElement()
		{
			Debug.AssertNotNull(m_OutputRef);
			var res = m_OutputRef.TryGetTarget(out var output);
			Debug.Assert(res);
			Debug.Assert(GodotObject.IsInstanceValid(output));

			var data = SerializeBaseInto<UETeleporterInputSerializationData>();
			data.OutputGL = output.GLocation;
			data.Delay = Delay;
			return Serializer.SerializeToElement(data);
		}
	}

	#endregion .Exstensions
	#region .Other




	#endregion .Other
	#endregion // .Inner Classes
}
