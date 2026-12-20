using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArFactory.Serialization;
using Godot;

namespace ArFactory;

public enum UnitTypeId
{
	Invalid = 0,
	Bin = 1,
	Branch = 2,
	Cloner = 3,
	Combiner = 4,
	Demander = 5,
	Platform = 6,
	Slider = 7,
	Supplier = 8,
	Updater = 9,
	UNTelporter = 10,
}

public class UnitManager : IDestroyable
{
	#region .Resource Stuff

	private static readonly Dictionary<UnitTypeId, UnitRes> ms_UnitResourceDict = [];

	public static UnitTypeId MakeTypeId(Type tu)
	{
		Debug.Assert(tu.IsAssignableTo(typeof(Unit)));
		if (tu == typeof(UNSlider)) return UNSlider.TypeId;
		if (tu == typeof(UNUpdater)) return UNUpdater.TypeId;
		if (tu == typeof(UNBranch)) return UNBranch.TypeId;
		if (tu == typeof(UNCloner)) return UNCloner.TypeId;
		if (tu == typeof(UNCombiner)) return UNCombiner.TypeId;
		if (tu == typeof(UNBin)) return UNBin.TypeId;
		if (tu == typeof(UNDemander)) return UNDemander.TypeId;
		if (tu == typeof(UNSupplier)) return UNSupplier.TypeId;
		if (tu == typeof(UNPlatform)) return UNPlatform.TypeId;
		else throw new NotImplementedException();
	}

	public static UnitTypeId MakeTypeId<TUnit>() where TUnit : Unit => MakeTypeId(typeof(TUnit));
	public static UnitTypeId TypeIdOf(Unit u) => MakeTypeId(u.GetType());

	public static Godot.Texture2D GetUnitTex(UnitTypeId id) => GetUnitInfo(id).Tex;
	public static Godot.PackedScene GetUnitScene(UnitTypeId id) => GetUnitInfo(id).Scene;

	private static UnitRes GetUnitInfo(UnitTypeId id)
	{
		Debug.Assert(Enum.IsDefined(id));
		var res = ms_UnitResourceDict.TryGetValue(id, out var unitRes);
		Debug.Assert(res, $"Forgot to add associated resources for {id}, fella");
		return unitRes;
	}

	private static void LoadResourcesFromDisk()
	{
		if (ms_UnitResourceDict.Count > 0)
		{
			return;
		}

		ms_UnitResourceDict.Add(UnitTypeId.Bin, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNBinScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNBinSpritePath),
		});
		ms_UnitResourceDict.Add(UnitTypeId.Branch, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNBranchScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNBranchSpritePath),
		});
		ms_UnitResourceDict.Add(UnitTypeId.Cloner, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNClonerScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNClonerSpritePath),
		});
		ms_UnitResourceDict.Add(UnitTypeId.Combiner, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNCombinerScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNCombinerSpritePath),
		});
		ms_UnitResourceDict.Add(UnitTypeId.Demander, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNDemanderScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNDemanderSpritePath),
		});
		ms_UnitResourceDict.Add(UnitTypeId.Slider, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNSliderScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNSliderSpritePath),
			CanFaceAllDirs = true,
		});
		ms_UnitResourceDict.Add(UnitTypeId.Supplier, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNSupplierScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNSupplierSpritePath),
		});
		ms_UnitResourceDict.Add(UnitTypeId.Updater, new()
		{
			Scene = GD.Load<Godot.PackedScene>(PathManager.UNUpdaterScenePath),
			Tex = GD.Load<Godot.Texture2D>(PathManager.UNUpdaterSpritePath),
		});
	}

	private readonly record struct UnitRes()
	{
		public required Godot.PackedScene Scene { get; init; }
		public required Godot.Texture2D Tex { get; init; }
		public bool CanFaceAllDirs { get; init; } = false;
	}

	#endregion .Resource Stuff
	#region .Non-Static Fields

	public WorldPanel World { get; private init; }

	private readonly List<Unit> m_Units = [];
	private readonly Dictionary<Unit, UnitExtension> m_Extensions = [];

	#endregion .Non-Static Fields

	public UnitManager(WorldPanel world)
	{
		this.World = world;
		World.Clearing += Clear;
		World.DimensionsChanged += OnWorld_DimensionsChanged;

		LoadResourcesFromDisk();
	}

	public IEnumerable<Unit> GetUnitsIter() => m_Units;

	/// <summary>
	/// Check if said unit is in here, and not already deleted or something.
	/// </summary>
	public bool HasUnit(Unit u) => m_Units.Contains(u);

	/// <summary>
	/// Returns the whichever unit that <paramref name="gloc"/> lands on. Disgards floating status.
	/// </summary>
	public Unit? GetUnit(Vector2I gloc, bool bIgnoreFloat = false)
	{
		return m_Units.FirstOrDefault(u => u.IsWithin(gloc, bIgnoreFloat));
	}

	public Unit? GetFloatingUnit(Vector2I gloc)
	{
		return m_Units.FirstOrDefault(u => u.IsFloating() && u.IsWithin(gloc, true));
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
		World.QueueRedraw();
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
			World.QueueRedraw();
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
		// Debug.Assert(object.ReferenceEquals(m_Extensions[ext.Parent], ext));
		m_Extensions.Remove(ext.Parent);
		World.QueueRedraw();
	}

	#endregion // .Event Handlers
	#region .Placement Functions

	public UNInjector PlaceInjector()
	{
		var injy = new UNInjector();
		AddUnit(injy);
		injy.Setup(World);
		return injy;
	}

	public UNSupplier PlaceSupplier(Vector2I gloc, Direction dir, int rate, IEnumerable<int> seq)
	{
		var suppy = UNSupplier.Instantiate();
		AddUnit(suppy);
		suppy.Setup(World, gloc, rate, dir, seq);
		return suppy;
	}

	public UNSlider PlaceSlider(Vector2I gloc, Direction dir, int rate = 1)
	{
		var slidy = UNSlider.Instantiate();
		AddUnit(slidy);
		slidy.Setup(World, gloc, rate, dir);
		return slidy;
	}

	public UNUpdater PlaceUpdater(Vector2I gloc, Direction dir, int rate, UNUpdater.UpdateType UpT)
	{
		var updater = UNUpdater.Instantiate();
		AddUnit(updater);
		updater.Setup(World, gloc, rate, dir, UpT);
		return updater;
	}

	public UNBin PlaceBin(Vector2I gloc)
	{
		var bin = UNBin.Instantiate();
		AddUnit(bin);
		bin.Setup(World, gloc);
		return bin;
	}

	public UNBranch PlaceBranch(Vector2I gloc, Direction dir, int rate, CmdIf.CheckType check, int value)
	{
		var bra = UNBranch.Instantiate();
		AddUnit(bra);
		bra.Setup(World, gloc, dir, rate, check, value);
		return bra;
	}

	public UNDemander PlaceDemander(Vector2I gloc, Direction dir, IEnumerable<int> seq)
	{
		var dem = UNDemander.Instantiate();
		AddUnit(dem);
		dem.Setup(World, gloc, dir, seq);
		return dem;
	}

	public UNCombiner PlaceCombiner(Vector2I gloc, Direction dir, int rate, BinaryOperation op)
	{
		var com = UNCombiner.Instantiate();
		AddUnit(com);
		com.Setup(World, gloc, dir, rate, op);
		return com;
	}

	public UNCloner PlaceCloner(Vector2I gloc, Direction dir, int rate)
	{
		var cloner = UNCloner.Instantiate();
		AddUnit(cloner);
		cloner.Setup(World, gloc, dir, rate);
		return cloner;
	}

	public UNTeleInput PlaceTeleInput(Vector2I gloc, Direction dir, int rate)
	{
		var teleIn = UNTeleInput.Instantiate();
		AddUnit(teleIn);
		teleIn.Setup(World, gloc, rate, dir);
		return teleIn;
	}

	public UNTeleOutput PlaceTeleOutput(Vector2I gloc, Direction dir, int delay)
	{
		var teleIn = UNTeleOutput.Instantiate();
		AddUnit(teleIn);
		teleIn.Setup(World, gloc, dir, delay);
		return teleIn;
	}

	public UNPlatform PlacePlatform(Vector2I gloc)
	{
		var plat = UNPlatform.Instantiate();
		AddUnit(plat);
		plat.Setup(World, gloc);
		return plat;
	}

	#endregion // Placement Functions
	#region .Serialization

	public JsonElement SerializeToElement()
	{
		var data = new UnitManagerSerializationData(m_Units.Count, m_Extensions.Count);
		foreach (var u in m_Units.Order(new UnitComparer()))
		{
			data.Units.Add(new TypeAndElem(u.GetType().Name, u.SerializeToElement()));
		}

		foreach (var ext in m_Extensions.Values.Order(new UnitExtensionComparer()))
		{
			data.Extensions.Add(new TypeAndElem(ext.GetType().Name, ext.SerializeToElement()));
		}

		return Serializer.SerializeToElement(data);
	}

	public void Deserialize(JsonElement elem)
	{
		var data = Debug.AsNonNull(Serializer.Deserialize<UnitManagerSerializationData>(elem));
		foreach (var su in data.Units)
		{
			Serializer.DeserializeUnit(su.TypeName, su.Elem, this);
		}
		foreach (var sext in data.Extensions)
		{
			Serializer.DeserializeUnitExtension(sext.TypeName, sext.Elem, this);
		}
	}

	private struct UnitManagerSerializationData(int unitCount, int extCount)
	{
		[JsonInclude] public List<TypeAndElem> Units = new(unitCount);
		[JsonInclude] public List<TypeAndElem> Extensions = new(extCount);
	}

	private record struct TypeAndElem(string TypeName, JsonElement Elem);

	private class UnitComparer : IComparer<Unit>
	{
		public int Compare(Unit? lhs, Unit? rhs)
		{
			Debug.Assert(lhs is not null);
			Debug.Assert(rhs is not null);
			if (lhs.GLocation.X == rhs.GLocation.X)
			{
				return lhs.GLocation.Y - rhs.GLocation.Y;
			}

			return lhs.GLocation.X - rhs.GLocation.X;
		}
	}

	private class UnitExtensionComparer : IComparer<UnitExtension>
	{
		public int Compare(UnitExtension? lhs, UnitExtension? rhs)
		{
			Debug.Assert(lhs is not null);
			Debug.Assert(rhs is not null);
			return new UnitComparer().Compare(lhs.Parent, rhs.Parent);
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
			var cellSize = Parent.World.CellSize;
			Parent.DrawRect(new Rect2(cellSize * 0.4f, 0.2f * cellSize), Godot.Colors.Pink);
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
			var cellSize = Parent.World.CellSize;
			var dirVec = m_TT switch
			{
				Kind.CounterClockwise => m_bIsToggled ? Parent.Dir.Rotate90().ToGrid() : Parent.Dir.Rotate270().ToGrid(),
				Kind.Clockwise => m_bIsToggled ? Parent.Dir.Rotate270().ToGrid() : Parent.Dir.Rotate90().ToGrid(),
				Kind.Flipper => Parent.Dir.Invert().ToGrid(),
				_ => throw new NotImplementedException(),
			};
			Parent.DrawLine(0.5f * cellSize, 0.5f * cellSize + 0.4f * Parent.World.CellWidth * (Vector2)dirVec,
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
			switch (m_TT)
			{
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
			Debug.Assert(m_Partner is not null);
			// if (m_Partner.TryGetTarget(out var ptner) )
			if (m_Partner.TryGetTarget(out var ptner)
				&& GodotObject.IsInstanceValid(ptner)
				&& !ptner.IsQueuedForDeletion())
			{
				var cellSize = Parent.World.CellSize;
				Parent.DrawLine(0.5f * cellSize, ptner!.Position - Parent.Position + 0.5f * cellSize, Godot.Colors.Pink);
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
			Debug.Assert(m_Partner is not null);
			var res = m_Partner.TryGetTarget(out var ptner);
			Debug.Assert(res, "m_Partner.TryGetTarget failed");
			Debug.Assert(GodotObject.IsInstanceValid(ptner) && !ptner.IsQueuedForDeletion());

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
			Debug.Assert(m_OutputRef is not null);
			if (m_OutputRef.TryGetTarget(out var ptner) && GodotObject.IsInstanceValid(ptner))
			{
				var cellSize = Parent.World.CellSize;
				Parent.DrawLine(0.5f * cellSize, ptner!.Position - Parent.Position + 0.5f * cellSize, Godot.Colors.Cyan);
			}
		}

		public override void OnSignal()
		{
		}

		public override void OnCommandsPended(Simulator.PendProxy pender)
		{
			Debug.Assert(m_OutputRef is not null);
			var res = m_OutputRef.TryGetTarget(out var output);
			// We are gonna assume there will always be an output.
			// This kinda defeats the purpose of making it a weak ref tho xd.
			Debug.Assert(res, "m_OutputRef.TryGetTarget failed");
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
			Debug.Assert(m_OutputRef is not null);
			var res = m_OutputRef.TryGetTarget(out var output);
			Debug.Assert(res, "m_OutputRef.TryGetTarget failed");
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
