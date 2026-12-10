using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Text.Json;
using ArFactory.Serialization;
using Godot;

namespace ArFactory;

public partial class Editor : Godot.Node2D
{
	#region .Nodes

	[NodePath("WorldPanel/Cam")]
	public WorldCamera WorldCam = null!;

	[NodePath("WorldPanel")]
	public WorldPanel World = null!;

	#region .Top Panel

	[NodePath("HUDLayer/TopPanel/HBox/MenuBar")]
	public Godot.MenuBar TopMenuBar = null!;

	[NodePath("HUDLayer/TopPanel/HBox/PlayTestButt")]
	public Godot.Button PlayTestButt = null!;

	[NodePath("HUDLayer/TopPanel/HBox/BackToEditButt")]
	public Godot.Button BackToEdittingButt = null!;

	[NodePath("%VeryifiedIndicatorLabel")]
	public Godot.Label VerifiedIndicatorLabel = null!;

	#endregion .Top Panel
	#region .Bottom Panel

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/ToolsHBox")]
	public Godot.HBoxContainer ToolsHBox = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox")]
	public Godot.HBoxContainer PlayHBox = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/PlayPan")]
	public Godot.Panel PlayControlsPan = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/PlayPan/MarCon/HBox/PlayButt")]
	public Godot.Button PlayButt = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/PlayPan/MarCon/HBox/HaltButt")]
	public Godot.Button HaltButt = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/PlayPan/MarCon/HBox/DebugButt")]
	public Godot.Button DebugButt = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox/TicksLabel")]
	public Godot.Label TicksLabel = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox/SpeedHSlider")]
	public Godot.HSlider SpeedSlider = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox/TickSpeedLabel")]
	public Godot.Label TickSpeedLabel = null!;

	#endregion .Bottom Panel

	[NodePath("HUDLayer/UnitPlacerMarCon/Pan")]
	public Godot.Panel UnitPlacerPanel = null!;

	[NodePath("HUDLayer/UnitPlacerMarCon/Pan/MarCon/GridCon")]
	public Godot.GridContainer UnitPickerGrid = null!;

	#endregion .Nodes
	#region .Non-Node Children

	public readonly Godot.Label CursorLabel = new ();
	public readonly Godot.Sprite2D CursorSprite = new();
	public readonly Godot.ButtonGroup ToolboxButtGroup = new() { AllowUnpress = true };
	public readonly Godot.PopupMenu AvailableUnitsMenu = new();

	#endregion .Non-Node Children

	public const int VersionNumber = 1;

	public static Editor Instantiate() => SceneManager.EditorScene.Instantiate<Editor>();

	#region .Non-Static Fields

	// Publics
	public string LevelFilePath => PathManager.InternalLevelNameToPath(LevelName);

	public string LevelName { get; private set; } = "";
	public float DefaultTickMillis = 300.0f;
	public Simulator Simy = null!;
	public UnitManager UniMan => m_UniMan!;


	// Privates
	private EditorState m_CurrState = null!;
	private UnitManager? m_UniMan;

	// Dev specific
	private List<Unit> m_RemovableUnits = [];
	private List<UnitTypeId> m_AvailableUnits = [];
	private bool m_bPlayTesting;
	private bool m_bVerified;


	
	private Stack<EditorOperation> m_OpStack = [];
	private void PushAndExecuteOperation(EditorOperation newOp)
	{
		m_OpStack.Push(newOp);
		newOp.Do();
	}
	private void Undo()
	{
		if (m_OpStack.TryPop(out var op))
		{
			op.Undo();
		}
	}

	private abstract class EditorOperation(Editor parentEditor)
	{
		protected Editor m_Editor = parentEditor;

		/// <summary>
		/// Called once and before <see cref="Undo"/>.
		/// </summary>
		public abstract void Do();

		/// <summary>
		/// The operation is discarded after one call of this after <see cref="Do"/>.
		/// </summary>
		public abstract void Undo();
	}

	private class EOUnitPlacement(Editor parentEditor, UnitTypeId utid, Direction dir) : EditorOperation(parentEditor)
	{
		public UniPlacement Placement = new(parentEditor, utid) { Dir = dir };
		public Vector2I GL = new(-1, -1);
		public Direction Dir = dir;

		public override void Do()
		{
			Debug.Assert(GL == new Vector2I(-1, -1)); // Must be called no more than once.
			var mgloc = m_Editor.World.GetMouseGridLocation();
			Debug.Assert(Unit.CanFitIn(m_Editor.World, mgloc, Placement.Dims, Placement.Dir));
			Placement.Butt.Place(m_Editor.UniMan, mgloc, Placement.Dir);
			GL = mgloc;
		}

		public override void Undo()
		{
			Debug.Assert(GL != new Vector2I(-1, -1)); // Must be called AFTER `Do`.
			var tgtUnit = m_Editor.UniMan.GetUnit(GL);
			Debug.AssertNotNull(tgtUnit);
			m_Editor.UniMan.DeleteUnit(tgtUnit!);
		}
	}

	private class EOUnitDeletion(Editor parentEditor, Vector2I gloc) : EditorOperation(parentEditor)
	{
		public Vector2I GL = gloc;
		public UnitTypeId UTId = UnitTypeId.Invalid;
		public Direction Dir;

		public override void Do()
		{
			Debug.Assert(UTId == UnitTypeId.Invalid); // Must be called no more than once
			var tgtUnit = m_Editor.UniMan.GetUnit(GL);
			Debug.AssertNotNull(tgtUnit);

			m_Editor.UniMan.DeleteUnit(tgtUnit!);
			UTId = UnitManager.TypeIdOf(tgtUnit!);
			Dir = tgtUnit!.Dir;
		}

		public override void Undo()
		{
			Debug.Assert(GL != new Vector2I(-1, -1)); // Must be AFTER `Do`.
			var info = Editor.GetUnitInfoForEditor(UTId);
			Debug.Assert(Unit.CanFitIn(m_Editor.World, GL, info.Dims, Dir));
			info.PlacementFunc.Invoke(m_Editor.UniMan, GL, Dir);
		}
	}

	/// <summary>
	/// Moves a unit from a tile to another, or to the same tile it's in.
	/// </summary>
	private class EOUnitMove(Editor parentEditor, Vector2I gfrom, Vector2I gto) : EditorOperation(parentEditor)
	{
		public Vector2I SrcGL = gfrom;
		public Vector2I DestGL = gto;

		public override void Do() => Move(SrcGL, DestGL);
		public override void Undo() => Move(DestGL, SrcGL);

		private void Move(Vector2I from, Vector2I to)
		{
			var tgtUnit = m_Editor.UniMan.GetUnit(from);
			Debug.AssertNotNull(tgtUnit);
			tgtUnit!.Deconstruct();
			tgtUnit.SetGLocation(to);
			tgtUnit.Construct();
		}
	}

	private class EOUnitRotation(Editor parentEditor, Vector2I gloc, Direction fromDir, Direction toDir) 
		: EditorOperation(parentEditor)
	{
		public Vector2I GL = gloc;
		public Direction SrcDir = fromDir;
		public Direction DestDir = toDir;

		public override void Do() => Rotate(SrcDir, DestDir);
		public override void Undo() => Rotate(DestDir, SrcDir);

		private void Rotate(Direction from, Direction to)
		{
			var tgtUnit = m_Editor.UniMan.GetUnit(GL);
			Debug.AssertNotNull(tgtUnit);
			// Debug.Assert(Unit.CanFitIn(m_Editor.World, GL, tgtUnit!.Dimensions, to));
			tgtUnit!.SetDirection(to);
		}
	}


	#endregion .Non-Static Fields



	#region .Editor Specific Info



	private static UnitInfoForEditor GetUnitInfoForEditor(UnitTypeId id)
	{
		return id switch
		{
			UnitTypeId.Bin => new()
			{
				PlacementFunc = static (um, l, d) => um.PlaceBin(l)
			},
			UnitTypeId.Branch => new()
			{
				Dims = new Vector2I(1, 2),
				PlacementFunc = static (um, l, d) => um.PlaceBranch(l, d, 2, CmdIf.CheckType.Greater, 0),
			},
			UnitTypeId.Cloner => new()
			{
				Dims = new Vector2I(1, 2),
				PlacementFunc = static (um, l, d) => um.PlaceCloner(l, d, 2),
			},
			UnitTypeId.Combiner => new()
			{
				Dims = new Vector2I(1, 2),
				PlacementFunc = static (um, l, d) => um.PlaceCombiner(l, d, 2, BinaryOperation.Add),
			},
			UnitTypeId.Demander => new()
			{
				PlacementFunc = static (um, l, d) => um.PlaceDemander(l, d, [2, 4, 6, 8, 10, 12])
			},
			UnitTypeId.Platform => new()
			{
				PlacementFunc = static (um, l, d) => um.PlacePlatform(l),
			},
			UnitTypeId.Slider => new()
			{
				CanFaceAllDirs = true,
				PlacementFunc = static (um, l, d) => um.PlaceSlider(l, d, 1),
			},
			UnitTypeId.Supplier => new()
			{
				PlacementFunc = static (um, l, d) => um.PlaceSupplier(l, d, 1, [1, 2, 3, 4, 5, 6]),
			},
			UnitTypeId.Updater => new()
			{
				PlacementFunc = static (um, l, d) => um.PlaceUpdater(l, d, 2, UNUpdater.UpdateType.Double),
			},
			_ => throw new NotImplementedException(),
		};
	}

	#endregion .Editor Specific Info
	#region .Init

	public void SetupAfterReady(string lvName, bool bDev)
	{
		LevelName = lvName;
		Debug.Assert(bDev, "User mode is not implemented yet");
	}

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		InitState();
		InitUniMan();
		InitSimy();
		InitWorldCam();
		InitSimButts();
		InitDimButts();
		InitSimSpeedSlider();
		InitUnitPicker();
		InitToolbox();
		InitCursorStuff();
		InitMenuBar();
	}

	private void InitState()
	{
		m_CurrState = new ESIdle(this);
		SwitchToDevInterface(bForce: true);
	}

	private void InitSimy()
	{
		Debug.AssertNotNull(m_UniMan is not null);
		Simy = new(World, UniMan);
		Simy.SimulationStarted += OnSimulationStart;
		Simy.SimulationEnded += OnSimulationEnd;
		Simy.Clock.TickEnded += OnSimulationTickEnded;
	}

	private void InitWorldCam()
	{
		WorldCam.Position = (Vector2)GetWindow().Size * 0.5f;
		WorldCam.MaxZoom = 1.0f;
		WorldCam.MinZoom = 0.3f;
	}

	private void InitUniMan()
	{
		Debug.Assert(World is not null);
		m_UniMan = new(World);
	}

	private void InitSimButts()
	{
		PlayButt.Pressed += OnPlayButt_Pressed;
		DebugButt.Pressed += OnDebugButt_Pressed;
		HaltButt.Pressed += OnHaltButt_Pressed;
		PlayTestButt.Pressed += OnPlayTestButt_Pressed;
		BackToEdittingButt.Pressed += OnBackToEdittingButt_Pressed;
	}

	private void InitDimButts()
	{
		World.DimensionsChanged += OnWorld_DimensionsChanged;
		UpdateDimInterface(World.Dimensions);
	}

	private void InitSimSpeedSlider()
	{
		SpeedSlider.ValueChanged += OnSpeedSlider_ValueChanged;
		SpeedSlider.Value = Simy.Clock.GetTickRate();
	}

	private void InitUnitPicker()
	{
		UnitPickerButt.ButtGroup.Pressed += OnUnitPicker_Pressed;

		AddUnitToDevPicker(UnitTypeId.Supplier, "Supplier");
		AddUnitToDevPicker(UnitTypeId.Slider, "Slider");
		AddUnitToDevPicker(UnitTypeId.Bin, "Bin");
		AddUnitToDevPicker(UnitTypeId.Branch, "Branch");
		AddUnitToDevPicker(UnitTypeId.Updater, "Updater");
		AddUnitToDevPicker(UnitTypeId.Demander, "Demander");
		AddUnitToDevPicker(UnitTypeId.Combiner, "Combiner");
		AddUnitToDevPicker(UnitTypeId.Cloner, "Cloner");
		AddUnitToDevPicker(UnitTypeId.Slider, "Teleporter")
			.OverridePlacementFunc((um, l, d) =>
			{
				var teleIn = (GetUnitInfoForEditor(UnitTypeId.Slider).PlacementFunc.Invoke(um, l, d) as UNSlider)!;
				SetState(new ESPlacingMatchingTeleOutput(this, teleIn));
				return teleIn;
			});
	}

	private UnitPickerButt AddUnitToDevPicker(UnitTypeId utid, string label)
	{
		var editInfo = GetUnitInfoForEditor(utid);
		var butt = UnitPickerButt.Instantiate();
		UnitPickerGrid.AddChild(butt);
		butt.SetupAfterReady(utid, label, editInfo.PlacementFunc);
		return butt;
	}

	private void InitCursorStuff()
	{
		CursorSprite.ApplyScale(Simy.World.CellWidth / 128.0f * Vector2.One);
		AddChild(CursorSprite);
		AddChild(CursorLabel);
	}

	private void InitToolbox()
	{
		AddToolToToolbox("MOVE", () => new ESMoveTool(this));
		AddToolToToolbox("ROTATE", () => new ESRotationTool(this));
	}

	private void AddToolToToolbox(string text, Func<EditorState> onClickFunc)
	{
		var butt = new Godot.Button
		{
			Text = text,
			CustomMinimumSize = new Vector2I(60, 0),
			ToggleMode = true,
			ButtonGroup = ToolboxButtGroup,
		};
		ToolsHBox.AddChild(butt);
		butt.Pressed += () =>
		{
			var newState = onClickFunc.Invoke();
			CursorLabel.Text = newState.GetType().Name;
			SetState(newState);
		};
	}

	private void InitMenuBar()
	{
		UpdateVerificationLabel();

		var filePM = TopMenuBar.GetNode<Godot.PopupMenu>("FilePopMen");
		filePM.AddItem("Save", 1);
		filePM.AddItem("Save as...", 2);
		filePM.AddItem("Back to Menu", 3);
		filePM.IdPressed += id =>
		{
			switch (id)
			{
				case 1: OnSave(); break;
				case 2: OnSaveAs(); break;
				case 3: OnBackButt_Pressed(); break;
				default: throw new NotImplementedException();
			}
		};

		var editPM = TopMenuBar.GetNode<Godot.PopupMenu>("EditPopMen");
		editPM.AddSubmenuNodeItem("World Dimesions", MakeDimPopup(), 1);
		InitAvailableUnitsPopup();
		editPM.AddSubmenuNodeItem("Available Units", AvailableUnitsMenu, 2);
	}

	private Godot.PopupMenu MakeDimPopup()
	{
		var res = new Godot.PopupMenu();
		var dims = new Vector2I[] {new(10, 7), new(15, 10), new(30, 20)};
		foreach (var (i, d) in dims.Index())
		{
			res.AddItem($"{d.X}x{d.Y}", i);
			res.SetItemMetadata(i, d);			
		}
		res.IdPressed += index => World.SetDimensions(res.GetItemMetadata((int)index).As<Vector2I>());
		return res;
	}

	private void InitAvailableUnitsPopup()
	{
		Debug.Assert(UnitPickerGrid.GetChildCount() > 0, "Available units menu must be initialized after the unit picker");
		
		foreach (var (i, butt) in UnitPickerGrid
			.GetChildrenOfType<UnitPickerButt>()
			.Where(butt => butt.UTId is not UnitTypeId.Supplier or UnitTypeId.Demander)
			.Index())
		{
			AvailableUnitsMenu.AddCheckItem(butt.Text);
			AvailableUnitsMenu.SetItemMetadata(i, (int)butt.UTId);
		}

		AvailableUnitsMenu.IndexPressed += retardedIndex =>
		{
			var index = (int)retardedIndex;
			AvailableUnitsMenu.ToggleItemChecked(index);

			// TODO: fix this hack...; it relies on the last loop.
			var butt = (UnitPickerGrid.GetChild(index) as UnitPickerButt)!;
			Debug.Assert(butt.Text == AvailableUnitsMenu.GetItemText(index));
			if (AvailableUnitsMenu.IsItemChecked(index))
			{
				AddToAvailableUnits(butt.UTId);
			}
			else
			{
				RemoveFromAvailableUnits(butt.UTId);
			}
		};

		AvailableUnitsMenu.HideOnCheckableItemSelection = false;
	}

	#endregion // Init
	#region .Dev Specific

	public bool IsPlayTesting() => m_bPlayTesting;

	public void SetLevelName(string newName)
	{
		LevelName = newName;
	}

	public void SwitchToDevUnitPicker(bool bForce = false)
	{
		if (bForce || IsPlayTesting())
		{
			foreach (var ch in UnitPickerGrid.GetChildren())
			{
				if (ch is UnitPickerButt butt)
				{
					butt.Show();
				}
			}
		}
	}

	public void SwitchToPlayUnitPicker(bool bForce = false)
	{
		if (bForce || !IsPlayTesting())
		{
			foreach (var ch in UnitPickerGrid.GetChildren())
			{
				if (ch is UnitPickerButt butt)
				{
					butt.Visible = m_AvailableUnits.Contains(butt.UTId);
				}
			}
		}
	}

	public void SwitchToDevInterface(bool bForce = false)
	{
		if (bForce || IsPlayTesting())
		{
			SwitchToDevUnitPicker(bForce);
			PlayControlsPan.Hide();
			PlayTestButt.Show();
			BackToEdittingButt.Hide();
			TopMenuBar.SetMenuHidden(1, false);
			m_bPlayTesting = false;
		}
	}

	public void SwitchToPlayInterface(bool bForce = false)
	{
		if (bForce || !IsPlayTesting())
		{
			SwitchToPlayUnitPicker(bForce: bForce);
			PlayControlsPan.Show();
			BackToEdittingButt.Show();
			PlayTestButt.Hide();
			TopMenuBar.SetMenuHidden(1, true);
			m_bPlayTesting = true;
		}
	}

	public void ToggleDevAndPlayInterface()
	{
		if (IsPlayTesting())
		{
			SwitchToDevInterface();
		}
		else
		{
			SwitchToPlayInterface();
		}
	}

	public void MarkUnitAsRemoveable(Unit unit)
	{
		throw new NotImplementedException();
	}

	public void AddToAvailableUnits(UnitTypeId id)
	{
		Debug.Assert(!m_AvailableUnits.Contains(id), $"Adding unit {id} more than once");
		m_AvailableUnits.Add(id);
	}

	public void RemoveFromAvailableUnits(UnitTypeId id)
	{
		Debug.Assert(m_AvailableUnits.Contains(id), $"Removing unit {id} even tho it's not even there");
		m_AvailableUnits.Remove(id);
	}

	public bool IsVerified() => m_bVerified;

	public void SetVerified(bool bVerified)
	{
		m_bVerified = bVerified;
		UpdateVerificationLabel();
	}

	#endregion .Dev Specific
	#region .Serialization

	public JsonElement SerializeToElement()
	{
		return Serializer.SerializeToElement(new LevelSerializationData
		{
			Version = VersionNumber,
			Name = LevelName,
			IsVerified = IsVerified(),
			AvailableUnits = m_AvailableUnits,
			WorldElem = Serializer.SerializeWorldPanel(World),
			UniManElem = Serializer.SerializeUnitManager(UniMan),
			RemoveableUnitGLs = [.. m_RemovableUnits.Select(u => u.GLocation)],
		});
	}

	public void Deserialize(string infoStr)
	{
		var data = Serializer.Deserialize<LevelSerializationData>(infoStr);
		Debug.AssertNotNull(data);

		Serializer.DeserializeWorldPanel(data!.WorldElem, World);
		Serializer.DeserializeUnitManager(data.UniManElem, UniMan);

		m_RemovableUnits = [.. data.RemoveableUnitGLs.Select(gloc => UniMan.GetUnit(gloc)!)];
		Debug.Assert(m_RemovableUnits.All(u => u is not null));
		DeserializeAvailableUnits(data);
		SetVerified(data.IsVerified);
		SetLevelName(data.Name);
	}

	private void DeserializeAvailableUnits(LevelSerializationData data)
	{
		m_AvailableUnits = data.AvailableUnits;
		for (int i = 0, itCount = AvailableUnitsMenu.ItemCount; i < itCount; ++i)
		{
			var mdata = AvailableUnitsMenu.GetItemMetadata(i);
			if (m_AvailableUnits.Contains((UnitTypeId)(int)mdata))
			{
				AvailableUnitsMenu.SetItemChecked(i, true);
			}
		}
	}

	#endregion // .Serialization
	#region .Godot Overrides

	public override void _UnhandledInput(Godot.InputEvent ev)
	{
		if (m_CurrState.CanDoCtrlZ() && ev.IsActionPressed(InputManager.Names.UIUndo))
		{
			Undo();
		}

		m_CurrState.OnUnhandledInput(ev);
	}

	public override void _Process(double dt)
	{
		m_CurrState.OnProcess(dt);
	}

	#endregion // .Godot Overrides
	#region .Signal Handlers

	private void OnSave()
	{
		var path = LevelFilePath;
		if (SaveManager.SaveInternalLevelToDisk(this))
		{
			Debug.PrintInfo($"Auto saved to '{path}'");
		}
		else Debug.Assert(false, Godot.FileAccess.GetOpenError().ToString());
	}

	private void OnSaveAs()
	{
		var dial = new Godot.FileDialog()
		{
			UseNativeDialog = true,
			Title = "Save Level",
			FileMode = Godot.FileDialog.FileModeEnum.SaveFile,
			Access = Godot.FileDialog.AccessEnum.Resources,
			Filters = ["*.json ; JSON save"],
			CurrentDir = PathManager.InternalLevelsFolderPath,
		};
		AddChild(dial);
		dial.FileSelected += path =>
		{
			if (!path.EndsWith(PathManager.LevelFileExtension))
			{
				path += PathManager.LevelFileExtension;
			}
			if (SaveManager.SaveInternalLevelToDisk(this))
			{
				Debug.PrintInfo("Saved");
			}
			else Debug.Assert(false, Godot.FileAccess.GetOpenError().ToString());

			LevelName = System.IO.Path.GetFileNameWithoutExtension(path);
			dial.QueueFree();
		};
		dial.Canceled += dial.QueueFree;
		dial.PopupCenteredRatio(0.7f);
	}

	private void OnBackButt_Pressed()
	{
		SceneManager.MoveToEditorSelectMenu(GetTree());
	}

	private void OnPlayButt_Pressed()
	{
		Debug.Assert(m_CurrState is ISimulationState);
		var simState = (m_CurrState as ISimulationState)!;
		simState.OnPlayButtPressed();
	}

	private void OnHaltButt_Pressed()
	{
		Debug.Assert(m_CurrState is ISimulationState);
		var simState = (m_CurrState as ISimulationState)!;
		simState.OnHaltButtPressed();
	}

	private void OnPlayTestButt_Pressed()
	{
		Debug.Assert(!IsPlayTesting());
		SwitchToPlayInterface();
		Debug.Assert(SaveManager.SaveInternalLevelToDisk(this));
	}

	private void OnBackToEdittingButt_Pressed()
	{
		Debug.Assert(IsPlayTesting());
		SwitchToDevInterface();
		Debug.Assert(SaveManager.LoadInternalLevelFromDisk(this));
	}

	private void OnDebugButt_Pressed()
	{
		Debug.Assert(m_CurrState is ISimulationState);
		var simState = (m_CurrState as ISimulationState)!;
		simState.OnDebugButtPressed();
	}

	private void OnSpeedSlider_ValueChanged(double newVal)
	{
		Simy.Clock.SetTickRate((float)newVal);
		TickSpeedLabel.Text = $"{Simy.Clock.GetTickRate()} tick/s";
	}

	private void OnUnitPicker_Pressed(Godot.BaseButton baseButt)
	{
		Debug.AssertIs(baseButt, typeof(Godot.Button));
		var butt = (baseButt as UnitPickerButt)!;
		if (ToolboxButtGroup.GetPressedButton() is { } b)
		{
			b.ButtonPressed = false;
		}

		SetState(new ESPlacingUnit(this, butt.UTId), bForce: m_CurrState is ESPlacingUnit);
	}

	private void OnToolbox_Pressed(Godot.BaseButton baseButt)
	{
		if (UnitPickerButt.ButtGroup.GetPressedButton() is { } b)
		{
			b.ButtonPressed = false;
		}
	}

	private void OnWorld_DimensionsChanged(Vector2I newDims)
	{
		UpdateDimInterface(newDims);
	}

	#endregion .Signal Handlers
	#region .Misc

	private void Reset()
	{
		World.Clear();
		Simy.Reset();
	}

	private void SyncButtStates()
	{
		m_CurrState.SyncButtStates();
	}

	private void OnSimulationStart()
	{
		Debug.Assert(m_CurrState is ESIdle);
		SetState(Simy.IsDebugging() ? new ESDebug(this) : new ESPlay(this));
		UpdateTickCountLabel();
	}

	private void OnSimulationEnd(bool bWin)
	{
		Debug.Assert(m_CurrState is ISimulationState);
		SetVerified(bWin);
		if (bWin && IsPlayTesting())
		{
			// Save new info (the fact that the level is verified)
			Debug.Assert(SaveManager.SaveInternalLevelToDisk(this));
		}
		SetState(new ESIdle(this));
	}

	private void OnSimulationTickEnded()
	{
		UpdateTickCountLabel();
	}

	private void SetState(EditorState newState, bool bForce = false)
	{
		if (bForce || newState.GetType() != m_CurrState.GetType())
		{
			m_CurrState = newState;
			m_CurrState.SyncButtStates();
		}
	}

	private void UpdateTickCountLabel()
	{
		TicksLabel.Text = $"tick: {Simy.Clock.GetTicksSinceStart()}";
	}

	private void UpdateDimInterface(Vector2I newDims)
	{
	}

	private void UpdateVerificationLabel()
	{
		VerifiedIndicatorLabel.Text = IsVerified() ? "✅" : "❌";
	}

	#endregion .Misc
	#region .Inner Classes
	#region .States

	private abstract class EditorState(Editor parent)
	{
		protected readonly Editor m_Editor = parent;

		public abstract void SyncButtStates();
		public abstract void OnUnhandledInput(Godot.InputEvent ev);

		public virtual void OnProcess(double dt) { }

		public virtual bool CanDoCtrlZ() => false;
		protected void SetState(EditorState newState)
		{
			m_Editor.SetState(newState);
		}

		protected void HideEverythingForButtSync()
		{
			// Hide everything first.
			// I could elemenate the extra marshalling by using in-between booleans but who cares bruh, this only
			// happens once in a while.
			m_Editor.PlayButt.Disabled = true;
			m_Editor.HaltButt.Disabled = true;
			m_Editor.DebugButt.Disabled = true;
			m_Editor.PlayHBox.Hide();
			m_Editor.ToolsHBox.Hide();
			m_Editor.CursorLabel.Hide();
			m_Editor.CursorSprite?.Hide();
			m_Editor.UnitPlacerPanel.Hide();
		}
	}

	/// <summary>
	/// For states valid during simulation.
	/// </summary>
	private interface ISimulationState
	{
		void OnPlayButtPressed();
		void OnDebugButtPressed();
		void OnHaltButtPressed();
	}

	private class ESIdle(Editor parent) : EditorState(parent), ISimulationState
	{
		public override bool CanDoCtrlZ() => true;
		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				var mev = (ev as Godot.InputEventMouse)!;
				var mgloc = m_Editor.World.PosToGrid(m_Editor.World.GetLocalMousePosition());
				switch (m_Editor.UniMan.GetUnit(mgloc)) {
				case UNUpdater updater:
					MakePopup(mev, [("2x", 0), ("x+1", 1), ("x-1", 2), ("-x", 3)], id =>
					{
						updater.SetUpdateType(id switch
						{
							0 => UNUpdater.UpdateType.Double,
							1 => UNUpdater.UpdateType.Increment,
							2 => UNUpdater.UpdateType.Decrement,
							3 => UNUpdater.UpdateType.Negate,
							_ => throw new NotImplementedException(),
						});
					});
					break;

				case UNCombiner combi:
					MakePopup(mev, [
						(combi.Operation is BinaryOperation.Add ? null : "x + x + ...", 0),
						(combi.Operation is BinaryOperation.Mul ? null : "x * x * x...", 1)],
						id =>
						{
							combi.SetOperation(id switch
							{
								0 => BinaryOperation.Add,
								1 => BinaryOperation.Mul,
								_ => throw new NotImplementedException(),
							});
						}
					);
					break;

				case UNSlider slid:
					MakePopup(mev, [
						(slid.IsLocked() ? "Unlock" : "Lock", 0),
						(m_Editor.UniMan.GetExtension(slid) is not UnitManager.UEConnector ? "Connect" : null, 1),
						(m_Editor.UniMan.GetExtension(slid) is not UnitManager.UEDirectionToggle ? "Make toggle" : null, 2),
						(m_Editor.UniMan.GetExtension(slid) is not UnitManager.UERuntimeLock ? "Make lock" : null, 3),
						(m_Editor.UniMan.GetExtension(slid) is { } ext ? $"Detach {ext.GetType().Name}" : null, 4),
						],
						id =>
						{
							switch (id)
							{
								case 0: // Lock
									if (slid.IsLocked())
									{
										slid.Unlock();
									}
									else
									{
										slid.Lock();
									}
									break;

								case 1: // Connector
									Debug.PrintVerbose("Connecting...");
									SetState(new ESConnectingUEConnector(m_Editor, slid));
									break;

								case 2: // Toggle
									m_Editor.UniMan.DetachExtensionFrom(slid);
									m_Editor.UniMan.AttachExtension(
										new UnitManager.UEDirectionToggle(slid, UnitManager.UEDirectionToggle.Kind.CounterClockwise));
									break;

								case 3: // RuntimeLock
									m_Editor.UniMan.DetachExtensionFrom(slid);
									m_Editor.UniMan.AttachExtension(new UnitManager.UERuntimeLock(slid));
									break;

								case 4: // Detaching
									m_Editor.UniMan.DetachExtensionFrom(slid);
									break;

								default:
									throw new NotImplementedException();
							}
						}
					);
					break;

				case UNBranch branch:
					MakePopup(mev, [
						(branch.Check is CmdIf.CheckType.Equal   ? null : "==", 0),
						(branch.Check is CmdIf.CheckType.Greater ? null :  ">", 1),
						(branch.Check is CmdIf.CheckType.Less    ? null :  "<", 2),
						],
						id =>
						{
							branch.SetCheck(id switch
							{
								0 => CmdIf.CheckType.Equal,
								1 => CmdIf.CheckType.Greater,
								2 => CmdIf.CheckType.Less,
								_ => throw new NotImplementedException(),
							});
						}
					);
					break;

				default:
					break;
				}
			}
			else if (Godot.Input.IsActionPressed(InputManager.Names.EdDelete, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					m_Editor.PushAndExecuteOperation(new EOUnitDeletion(m_Editor, m_Editor.World.GetMouseGridLocation()));
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.EdUnitPick))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					var id = UnitManager.MakeTypeId(u.GetType());
					foreach (var child in m_Editor.UnitPickerGrid.GetChildren())
					{
						if (child is UnitPickerButt butt && butt.UTId == id)
						{
							butt.ButtonPressed = true;
							break;
						}
					}
				}
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.PlayButt.Disabled = false;
			m_Editor.DebugButt.Disabled = false;
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
		}

		public void OnDebugButtPressed()
		{
			m_Editor.Simy.StartAndPause();
			SetState(new ESDebug(m_Editor));
		}

		public void OnHaltButtPressed()
		{
			throw new InvalidProgramException();
		}

		public void OnPlayButtPressed()
		{
			m_Editor.Simy.Start();
			SetState(new ESPlay(m_Editor));
		}

		private void MakePopup(Godot.InputEventMouse mev, IEnumerable<(string? Name, int id)> items, Action<int> pressFunc)
		{ // TODO: Reuse the same instance!
			var men = new Godot.PopupMenu();
			foreach (var (name, id) in items.Where(it => !string.IsNullOrEmpty(it.Name)))
			{
				men.AddItem(name, id);
			}
			men.IdPressed += id => pressFunc.Invoke((int)id);
			men.PopupHide += () =>
			{
				m_Editor.RemoveChild(men);
				men.QueueFree();
			};
			m_Editor.AddChild(men);
			// men.Position = (Vector2I)mev.GlobalPosition;
			men.Position = (Vector2I)m_Editor.GetGlobalMousePosition();
			men.Popup();
		}
	}

	private class ESPlacingUnit(Editor parent, UnitTypeId uid) : EditorState(parent)
	{
		public Godot.Label CursorLabel => m_Editor.CursorLabel;
		public Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public UniPlacement Placement = new(parent, uid);

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				SetState(new ESIdle(m_Editor));
				Placement.Butt.ButtonPressed = false;
			}
			else if (Godot.Input.IsActionPressed(InputManager.Names.LeftClick, true))
			{
				var mousePos = m_Editor.GetLocalMousePosition();
				if (m_Editor.World.GetWorldRect().HasPoint(mousePos))
				{
					Vector2I mgloc = m_Editor.World.GetMouseGridLocation();
					if (Unit.CanFitIn(m_Editor.World, mgloc, Placement.Dims, Placement.Dir))
					{
						m_Editor.PushAndExecuteOperation(new EOUnitPlacement(m_Editor, Placement.Butt.UTId, Placement.Dir));
					}
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.EdRotate, true))
			{
				Placement.Rotate();
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
			CursorSprite.Show();
		}

		public override void OnProcess(double dt)
		{
			Placement.OnProcess(dt);
		}
	}

	private class ESConnectingUEConnector : EditorState
	{
		public readonly Unit ConnectorUnit;
		public Godot.Label CursorLabel => m_Editor.CursorLabel;

		public ESConnectingUEConnector(Editor parent, Unit connectorUnit) : base(parent)
		{
			ConnectorUnit = connectorUnit;
			CursorLabel.Text = "Connecting...";
		}

		public override void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is UNSlider tgtSlid)
				{
					if (tgtSlid == ConnectorUnit)
					{
						Debug.PrintVerbose("Hit the connecting slider bruh...");
					}
					else
					{
						var connSlid = (ConnectorUnit as UNSlider)!;
						m_Editor.UniMan.DetachExtensionFrom(connSlid);
						m_Editor.UniMan.AttachExtension(new UnitManager.UEConnector(connSlid, tgtSlid));
						Debug.PrintVerbose($"Connected slider on {connSlid!.GLocation} to the one on {tgtSlid.GLocation}");
						SetState(new ESIdle(m_Editor));
					}
				}
				else
				{
					Debug.PrintVerbose("Hit nothing and cancelled anyway");
					SetState(new ESIdle(m_Editor));
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				Debug.PrintVerbose("Lock cancelled");
				SetState(new ESIdle(m_Editor));
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
			m_Editor.CursorLabel.Show();
		}
	}

	private class ESPlacingMatchingTeleOutput : EditorState
	{
		public readonly UNSlider MatchingInput;
		public Godot.Label CursorLabel => m_Editor.CursorLabel;
		public Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public UniPlacement Placement;

		public ESPlacingMatchingTeleOutput(Editor parent, UNSlider teleIn) : base(parent)
		{
			MatchingInput = teleIn;
			Placement = new(parent, UnitTypeId.Slider) { Prefix = "Out: " };
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				var mgloc = m_Editor.World.GetMouseGridLocation();
				if (Unit.CanFitIn(m_Editor.World, mgloc, Vector2I.One, Direction.East))
				{
					var teleOut = m_Editor.UniMan.PlaceSlider(mgloc, Placement.Dir, 1);
					m_Editor.UniMan.AttachExtension(new UnitManager.UETeleporter(MatchingInput, teleOut, 2));
					SetState(new ESPlacingUnit(m_Editor, UnitTypeId.Slider));
				}
				else
				{
					Debug.PrintVerbose("Nope, doesn't fit");
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				m_Editor.UniMan.DeleteUnit(MatchingInput);
				Debug.PrintVerbose("Cancelled");
				SetState(new ESPlacingUnit(m_Editor, UnitTypeId.Slider));
			}
			if (Godot.Input.IsActionJustPressed(InputManager.Names.EdRotate, true))
			{
				Placement.Rotate();
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
			m_Editor.CursorLabel.Show();
			m_Editor.CursorSprite.Show();
		}

		public override void OnProcess(double dt)
		{
			Placement.OnProcess(dt);
		}
	}

	private class ESMoveTool : EditorState
	{
		public Godot.Label CursorLabel => m_Editor.CursorLabel;

		public ESMoveTool(Editor parent) : base(parent)
		{
			CursorLabel.Text = nameof(ESMoveTool);
		}

		public override void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
		}

		public override bool CanDoCtrlZ() => true;
		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					var movedUnit = u;
					movedUnit.Deconstruct();
					Debug.PrintVerbose($"Picked up a {u.GetType().Name}");
					SetState(new ESPlacingMovedUnit(m_Editor, movedUnit));
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				Debug.PrintVerbose("Cancelled move tool");
				SetState(new ESIdle(m_Editor));
				m_Editor.ToolboxButtGroup.GetPressedButton().ButtonPressed = false;
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
			m_Editor.CursorLabel.Show();
		}
	}

	private class ESPlacingMovedUnit : EditorState
	{
		public Godot.Label CursorLabel => m_Editor.CursorLabel;
		public Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public readonly Unit FloatingUnit;
		public UniPlacement Placement;

		public ESPlacingMovedUnit(Editor parent, Unit movedUnit) : base(parent)
		{
			FloatingUnit = movedUnit;
			Placement = new(parent, UnitManager.TypeIdOf(movedUnit))
			{
				// Prefix = $"Moving a {FloatingUnit.GetType().Name} (",
				// Postfix = ")",
				Dir = movedUnit.Dir,
			};
		}

		public override void OnProcess(double dt)
		{
			Placement.OnProcess(dt);
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				Debug.PrintVerbose("Cancelled moving.");
				FloatingUnit.Construct(); // Where it originally was.
				// CursorLabel.Text = nameof(ESMoveTool);
				SetState(new ESMoveTool(m_Editor));
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				var mousePos = m_Editor.GetLocalMousePosition();
				if (m_Editor.World.GetWorldRect().HasPoint(mousePos))
				{
					var mgloc = m_Editor.World.GetMouseGridLocation();
					if (Unit.CanFitIn(m_Editor.World, mgloc, FloatingUnit))
					{
						Debug.PrintVerbose($"Moved a {FloatingUnit.GetType().Name} from {FloatingUnit.GLocation} to {mgloc}");
						FloatingUnit.Construct(); // Where it originally was, the operation requires it constructed.
						m_Editor.PushAndExecuteOperation(new EOUnitMove(m_Editor, FloatingUnit.GLocation, mgloc));
						SetState(new ESMoveTool(m_Editor));
					}
					else
					{
						Debug.PrintVerbose("Nope, doesn't fit.");
					}
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.EdRotate, true))
			{
				Placement.Rotate();
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
			m_Editor.CursorLabel.Show();
			m_Editor.CursorSprite.Show();
		}
	}

	private class ESRotationTool(Editor parent) : EditorState(parent)
	{
		public override bool CanDoCtrlZ() => true;
		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (Godot.Input.IsActionJustPressed(InputManager.Names.EdRotationToolNorm, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					if (GetUnitInfoForEditor(UnitManager.TypeIdOf(u)).CanFaceAllDirs)
					{
						Debug.PrintVerbose($"Rotated a {u.GetType().Name} by 90 degrees");
						m_Editor.PushAndExecuteOperation(new EOUnitRotation(m_Editor, u.GLocation, u.Dir, u.Dir.Rotate90()));
					}
					else
					{
						Debug.PrintVerbose($"Flipped a {u.GetType().Name}");
						m_Editor.PushAndExecuteOperation(new EOUnitRotation(m_Editor, u.GLocation, u.Dir, u.Dir.Invert()));
					}
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.EdRotationToolAlt, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					if (GetUnitInfoForEditor(UnitManager.TypeIdOf(u)).CanFaceAllDirs)
					{
						Debug.PrintVerbose($"Rotated a {u.GetType().Name} by -90 degrees");
						m_Editor.PushAndExecuteOperation(new EOUnitRotation(m_Editor, u.GLocation, u.Dir, u.Dir.Rotate270()));
					}
					else
					{
						Debug.PrintVerbose($"Flipped a {u.GetType().Name}");
						m_Editor.PushAndExecuteOperation(new EOUnitRotation(m_Editor, u.GLocation, u.Dir, u.Dir.Invert()));
					}
				}
			}
			else if (Godot.Input.IsActionJustPressed(InputManager.Names.RightClick))
			{
				Debug.PrintVerbose("Cancelled rotation tool");
				SetState(new ESIdle(m_Editor));
				m_Editor.ToolboxButtGroup.GetPressedButton().ButtonPressed = false;
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerPanel.Show();
		}
	}

	private class ESPlay(Editor parent) : EditorState(parent), ISimulationState
	{
		public override void OnUnhandledInput(Godot.InputEvent ev) { }
		public override void OnProcess(double dt)
		{
			m_Editor.Simy.DoPerFrame(dt);
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.HaltButt.Disabled = false;
			m_Editor.DebugButt.Disabled = false;
			m_Editor.PlayHBox.Show();
		}

		public void OnDebugButtPressed()
		{
			m_Editor.Simy.Pause();
			SetState(new ESDebug(m_Editor));
		}

		public void OnHaltButtPressed()
		{
			m_Editor.Simy.Halt();
			SetState(new ESIdle(m_Editor));
		}

		public void OnPlayButtPressed()
		{
			throw new NotImplementedException();
		}
	}

	private class ESDebug(Editor parent) : EditorState(parent), ISimulationState
	{
		public override void OnUnhandledInput(Godot.InputEvent ev) { }
		public override void OnProcess(double dt)
		{
			m_Editor.Simy.DoPerFrame(dt);
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.PlayButt.Disabled = false;
			m_Editor.HaltButt.Disabled = false;
			m_Editor.DebugButt.Disabled = false;
			m_Editor.PlayHBox.Show();
		}

		public void OnDebugButtPressed()
		{
			if (!m_Editor.Simy.IsPaused()) // Spamming the debug key while the tick is in progress.
			{
				return;
			}

			m_Editor.Simy.TickOnce();
		}

		public void OnHaltButtPressed()
		{
			m_Editor.Simy.Halt();
			SetState(new ESIdle(m_Editor));
		}

		public void OnPlayButtPressed()
		{
			m_Editor.Simy.Resume();
			SetState(new ESPlay(m_Editor));
		}
	}

	#endregion // .States

	#region .Other

	private struct UniPlacement
	{
		public readonly Godot.Label CursorLabel => m_Editor.CursorLabel;
		public readonly Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public readonly UnitPickerButt Butt => (UnitPickerButt.ButtGroup.GetPressedButton() as UnitPickerButt)!;
		public Direction Dir
		{
			readonly get => m_Dir;
			set
			{
				m_Dir = value;
				UpdateCursorLabel();
				UpdateCursorSprite();
			}
		}

		public string Prefix
		{
			readonly get => m_Prefix;
			set
			{
				m_Prefix = value;
				UpdateCursorLabel();
			}
		}

		public string Postfix
		{
			readonly get => m_Postfix;
			set
			{
				m_Postfix = value;
				UpdateCursorLabel();
			}
		}

		public readonly bool CanFaceAllDirs => m_Info.CanFaceAllDirs;
		public readonly Vector2I Dims => m_Info.Dims;

		private readonly UnitInfoForEditor m_Info;
		private readonly Editor m_Editor;
		private string m_Prefix;
		private string m_Postfix;
		private Direction m_Dir = Direction.East;

		public UniPlacement(Editor parentEditor, UnitTypeId utid)
		{
			m_Prefix = string.Empty;
			m_Postfix = string.Empty;
			m_Editor = parentEditor;
			m_Info = Editor.GetUnitInfoForEditor(utid);

			CursorSprite.Texture = UnitManager.GetUnitTex(utid);

			UpdateCursorLabel();
			UpdateCursorSprite();
		}

		public void Rotate()
		{
			Dir = m_Info.CanFaceAllDirs ? Dir.Rotate90() : Dir is Direction.East ? Direction.West : Direction.East;
			UpdateCursorLabel();
			UpdateCursorSprite();
		}

		public readonly void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
			var snappedMousePos = m_Editor.World.GetMouseSnappedPosition();
			CursorSprite.Position = snappedMousePos + 0.5f * m_Editor.World.CellWidth * (Vector2)m_Info.Dims;
			var mgloc = m_Editor.World.GetMouseGridLocation();
			CursorSprite.SelfModulate = Unit.CanFitIn(m_Editor.World, mgloc, m_Info.Dims, Dir)
				? Godot.Colors.White * 0.7f
				: Godot.Colors.Red   * 0.7f;
		}

		private readonly void UpdateCursorLabel()
		{
			CursorLabel.Text = $"{Prefix}{m_Dir}{Postfix}";
		}

		private readonly void UpdateCursorSprite()
		{
			CursorSprite.Rotation = m_Dir switch
			{
				Direction.North => -0.5f * MathF.PI,
				Direction.East  => 0f,
				Direction.South => +0.5f * MathF.PI,
				Direction.West  => MathF.PI,
				_ => throw new NotImplementedException(),
			};
		}
	}

	private struct UnitInfoForEditor()
	{
		public Vector2I Dims = Vector2I.One;
		public bool CanFaceAllDirs = false;
		public required UnitPickerButt.UnitPlacementFunc PlacementFunc;
	}

	#endregion // .Other
	#endregion // .Inner Classes
}
