using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using ArFactory.Serialization;
using Godot;

namespace ArFactory;

public partial class LevelEditor : Godot.Node2D
{
	#region .Nodes

	[NodePath("WorldPanel/Cam")]
	public WorldCamera WorldCam = null!;

	[NodePath("WorldPanel")]
	public WorldPanel World = null!;

	[NodePath("%DialPanel")]
	public Godot.Panel DialPanel = null!;

	#region .Top Panel

	[NodePath("HUDLayer/TopPanel/HBox/MenuBar")]
	public Godot.MenuBar TopMenuBar = null!;

	[NodePath("HUDLayer/TopPanel/HBox/PlayTestButt")]
	public Godot.Button PlayTestButt = null!;

	[NodePath("HUDLayer/TopPanel/HBox/BackToEditButt")]
	public Godot.Button BackToEdittingButt = null!;

	[NodePath("%VeryifiedIndicatorLabel")]
	public Godot.Label VerifiedIndicatorLabel = null!;

	[NodePath("HUDLayer/TopPanel/HBox/CornerMenuHBox")]
	public Godot.HBoxContainer CornerMenuHBox = null!;

	[NodePath("%CornerMenuButt")]
	public Godot.Button CornerMenuButt = null!;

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

	#region .CornerMenu

	[NodePath("%MenuSaveButt")] public Godot.Button MenuSaveButt = null!;
	[NodePath("%MenuOptionsButt")] public Godot.Button MenuOptionsButt = null!;
	[NodePath("%MenuBackButt")] public Godot.Button MenuBackButt = null!;
	[NodePath("%MenuQuitButt")] public Godot.Button MenuQuitButt = null!;

	#endregion .CornerMenu
	#endregion .Nodes
	#region .Non-Node Children

	public readonly Godot.Label CursorLabel = new();
	public readonly Godot.Sprite2D CursorSprite = new();
	public readonly Godot.ButtonGroup ToolboxButtGroup = new() { AllowUnpress = true };
	public readonly Godot.PopupMenu AvailableUnitsMenu = new();

	#endregion .Non-Node Children

	public static Godot.Color UnitRestrTaintColor => Godot.Colors.DarkGray;

	public static LevelEditor Instantiate() => SceneManager.EditorScene.Instantiate<LevelEditor>();

	#region .Non-Static Fields

	// Publics
	public string LevelFilePath => PathManager.GenerateLevelPath(LevId, LevelName);
	public string SolutionFilePath => PathManager.GenerateSolutionPath(LevId, LevelName, SlotIndex);

	public LevelId LevId { get; private set; } = LevelId.Invalid;
	public int SlotIndex { get; private set; } = 0;
	public string LevelName { get; private set; } = "";
	public float DefaultTickMillis = 300.0f;
	public Simulator Simy = null!;
	public UnitManager UniMan = null!;
	public SelectionManager SeleMan = null!;
	public readonly UndoManager UndoMan;

	// Privates
	private EditorState m_CurrState = null!;
	private Godot.Control.CursorShape m_DefaultCursorShape;

	// Dev specific

	/// <summary>
	/// Units available for use in solutions to the current level.
	/// </summary>
	private readonly List<UnitTypeId> m_AvailableUnits = [];

	/// <summary>
	/// Wether we are making a level, tested said level, or a player is solving said level.
	/// </summary>
	private EditorMode m_Mode = EditorMode.Making;

	/// <summary>
	/// Wether the level is verified or passed, based on wether we are making or solving.
	/// </summary>
	private bool m_bVerified;

	/// <summary>
	/// Units that can not be deleted when solving.
	/// </summary>
	private readonly Dictionary<Unit, UnitRestriction> m_UnitRestrs = [];

	#endregion .Non-Static Fields
	#region .Editor Specific Info

	public static UnitInfoForEditor GetUnitInfoForEditor(UnitTypeId id)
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

	public LevelEditor()
	{
		UndoMan = new(this);
	}

	public void SetupAfterReady(LevelId lvid, bool bDev)
	{
		Debug.Assert(GetParent() is not null);
		SetLevelId(lvid);
		SetLevelName(SaveManager.StatReg.GetName(lvid));
		m_Mode = bDev ? EditorMode.Making : EditorMode.Solving;
		if (!bDev)
		{
			SwitchToPlayInterface();
		}
	}

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		InitState();
		InitUniMan();
		InitSeleMan();
		InitSimy();
		InitWorldCam();
		InitSimButts();
		InitDimButts();
		InitSimSpeedSlider();
		InitUnitPicker();
		InitToolbox();
		InitCursorStuff();
		InitMenuBar();
		InitDialPanel();
	}

	private void InitState()
	{
		m_CurrState = new ESIdle(this);
		SwitchToDevInterface(bForce: true);
		m_DefaultCursorShape = World.MouseDefaultCursorShape;
		World.Clearing += () =>
		{
			SetVerified(false);
			foreach (var u in m_UnitRestrs.Keys.ToArray()) { RemoveAllRestrictionsFromUnit(u); }
		};
	}

	private void InitSimy()
	{
		Debug.Assert(UniMan is not null);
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
		UniMan = new(World);
	}

	private void InitSeleMan()
	{
		Debug.Assert(World is not null);
		SeleMan = new(this);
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
				var teleIn = (UNSlider)GetUnitInfoForEditor(UnitTypeId.Slider).PlacementFunc(um, l, d);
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

		var offset = UnitPickerGrid.GetChildCount();
		if (offset < 10)
		{
			// var key = (Godot.Key)((int)Godot.Key.Key0 + offset);
			// butt.Shortcut = new() { Events = [new InputEventKey { Keycode = key }] };
		}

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
		AddToolToToolbox("MOVE", () => new ESMoveTool(this), Godot.Control.CursorShape.Move);
		AddToolToToolbox("ROTATE", () => new ESRotationTool(this), Godot.Control.CursorShape.Busy);
	}

	private void AddToolToToolbox(string text, Func<EditorState> onClickFunc, Godot.Control.CursorShape cursorShape)
	{
		var butt = new Godot.Button
		{
			Text = text,
			CustomMinimumSize = new Vector2I(60, 0),
			ToggleMode = true,
			ButtonGroup = ToolboxButtGroup,
			MouseDefaultCursorShape = cursorShape,
		};
		ToolsHBox.AddChild(butt);
		butt.Pressed += () =>
		{
			var newState = onClickFunc();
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
				case 1: OnTopMenuBar_Save(); break;
				case 2: OnTopMenuBar_SaveAs(); break;
				case 3: OnTopMenuBar_Back(); break;
				default: throw new NotImplementedException();
			}
		};

		var editPM = TopMenuBar.GetNode<Godot.PopupMenu>("EditPopMen");
		editPM.AddSubmenuNodeItem("World Dimesions", MakeDimPopup(), 1);
		InitAvailableUnitsPopup(); /// Populates <see cref="AvailableUnitsMenu"/>
		editPM.AddSubmenuNodeItem("Available Units", AvailableUnitsMenu, 2);

		SetSelectionMenuVisibility(false);
		var selectionPM = TopMenuBar.GetNode<Godot.PopupMenu>("SelectionPopMen");
		selectionPM.AddSubmenuNodeItem("Unit Restrictions", MakeUnitRestrictionsSubMenu(), 1);
	}

	private Godot.PopupMenu MakeDimPopup()
	{
		var res = new Godot.PopupMenu();
		var dims = new Vector2I[] { new(10, 7), new(15, 10), new(30, 20) };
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
		Debug.Assert(UnitPickerGrid is not null, "Available units menu must be initialized after the unit picker");
		Debug.Assert(UnitPickerGrid.GetChildCount() > 0, "Available units menu must be initialized after the unit picker");

		foreach (var (i, butt) in UnitPickerGrid.GetChildren().OfType<UnitPickerButt>().Index())
		{
			if (butt.UTId is not UnitTypeId.Supplier or UnitTypeId.Demander)
			{
				AvailableUnitsMenu.AddCheckItem(butt.Text, i);
				AvailableUnitsMenu.SetItemMetadata(AvailableUnitsMenu.GetItemIndex(i), (int)butt.UTId);
			}
		}

		AvailableUnitsMenu.IndexPressed += retardedIndex =>
		{
			var index = (int)retardedIndex;
			var utid = AvailableUnitsMenu.GetItemMetadata(index).As<UnitTypeId>();
			if (AvailableUnitsMenu.IsItemChecked(index))
			{
				RemoveFromAvailableUnits(utid);
			}
			else
			{
				AddToAvailableUnits(utid);
			}
		};

		AvailableUnitsMenu.HideOnCheckableItemSelection = false;
	}

	private PopupMenu MakeUnitRestrictionsSubMenu()
	{
		var res = new Godot.PopupMenu();
		res.AddItem("Can be Moved and Deleted", 1);
		res.AddItem("Can be Moved Only", 2);
		res.AddItem("Can't be Moved nor Deleted", 3);
		res.IdPressed += id =>
		{
			var restr = id switch
			{
				1 => new UnitRestriction(CanMove: true, CanDelete: true),
				2 => new UnitRestriction(CanMove: true, CanDelete: false),
				3 => new UnitRestriction(CanMove: false, CanDelete: false),
				_ => throw new NotImplementedException(),
			};

			foreach (var u in SeleMan.SelectedUnits) { SetUnitRestrictions(u, restr); }
		};
		return res;
	}

	private void InitDialPanel()
	{
		DialPanel.Hide();
		CornerMenuButt.Pressed += OnCornerMenuButt_Pressed;
		MenuSaveButt.Pressed += OnMenuSaveButt_Pressed;
		MenuOptionsButt.Pressed += OnMenuOptionsButt_Pressed;
		MenuBackButt.Pressed += OnMenuBackButt_Pressed;
		MenuQuitButt.Pressed += OnMenuQuitButt_Pressed;
		DialPanel.GuiInput += ev =>
		{
			const Godot.MouseButtonMask lrFlag = Godot.MouseButtonMask.Left | Godot.MouseButtonMask.Right;
			if (ev is InputEventMouseButton mev && (mev.ButtonMask & lrFlag) != 0)
			{
				DialPanel.Hide();
			}
		};
	}

	#endregion // Init
	#region .Dev Specific

	/// <summary>
	/// If we are creating a new level and testing it, 
	/// NOT testing your solution while playing a verified level.
	/// </summary>
	public bool IsTesting() => m_Mode is EditorMode.Testing;
	public bool IsSolving() => m_Mode is EditorMode.Solving;

	public void SetLevelId(LevelId newlvid)
	{
		LevId = newlvid;
	}

	public void SetSlotIndex(int slotIndex)
	{
		Debug.Assert(DynamicRegistry.IsValidSlotIndex(slotIndex));
		SlotIndex = slotIndex;
	}

	public void SetLevelName(string newName)
	{
		LevelName = newName;
	}

	public void SwitchToDevUnitPicker(bool bForce = false)
	{
		if (bForce || IsTesting())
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

	public void SwitchToTestUnitPicker(bool bForce = false)
	{
		if (bForce || !IsTesting())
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

	public void SwitchToDevInterface(bool bForce = false) => SwitchToInterfaceImpl(
		bForce: bForce || IsTesting(),
		bPlayUnitPicker: false,
		bShowPlayControls: false,
		bShowPlayTestButt: true,
		bShowBackToEdittingButt: false,
		bShowEditMenu: true,
		bShowFileMenu: true,
		bShowCornerMenu: false,
		mode: EditorMode.Making,
		bShowVerifiedLabel: true
	);

	public void SwitchToTestInterface(bool bForce = false) => SwitchToInterfaceImpl(
		bForce: bForce || !IsTesting(),
		bPlayUnitPicker: true,
		bShowPlayControls: true,
		bShowPlayTestButt: false,
		bShowBackToEdittingButt: true,
		bShowEditMenu: false,
		bShowFileMenu: false,
		bShowCornerMenu: false,
		mode: EditorMode.Testing,
		bShowVerifiedLabel: true
	);

	public void SwitchToPlayInterface(bool bForce = false) => SwitchToInterfaceImpl(
		bForce: bForce || !IsSolving(),
		bPlayUnitPicker: true,
		bShowPlayControls: true,
		bShowPlayTestButt: false,
		bShowBackToEdittingButt: false,
		bShowEditMenu: false,
		bShowFileMenu: false,
		bShowCornerMenu: true,
		mode: EditorMode.Solving,
		bShowVerifiedLabel: false
	);

	private void SwitchToInterfaceImpl(
		bool bForce,
		bool bPlayUnitPicker,
		bool bShowPlayControls,
		bool bShowPlayTestButt,
		bool bShowBackToEdittingButt,
		bool bShowEditMenu,
		bool bShowFileMenu,
		bool bShowCornerMenu,
		bool bShowVerifiedLabel,
		EditorMode mode)
	{
		if (!bForce) { return; }
		if (bPlayUnitPicker) { SwitchToTestUnitPicker(bForce: bForce); }
		else { SwitchToDevUnitPicker(bForce: bForce); }
		PlayControlsPan.Visible = bShowPlayControls;
		BackToEdittingButt.Visible = bShowBackToEdittingButt;
		PlayTestButt.Visible = bShowPlayTestButt;
		SetEditMenuVisibility(bShowEditMenu);
		SetFileMenuVisibility(bShowFileMenu);
		if (bShowCornerMenu)
		{
			TopMenuBar.Hide();
			CornerMenuHBox.Show();
		}
		else
		{
			TopMenuBar.Show();
			CornerMenuHBox.Hide();
		}
		SetMode(mode);
		VerifiedIndicatorLabel.Visible = bShowVerifiedLabel;
		SetState(new ESIdle(this));
	}

	private EditorMode GetMode() => m_Mode;
	private void SetMode(EditorMode newMode)
	{
		m_Mode = newMode;
	}

	public void AddToAvailableUnits(UnitTypeId utid)
	{
		Debug.Assert(!m_AvailableUnits.Contains(utid), $"Adding unit {utid} more than once");
		m_AvailableUnits.Add(utid);
		for (var i = 0; i < AvailableUnitsMenu.ItemCount; ++i)
		{
			if (AvailableUnitsMenu.GetItemMetadata(i).As<UnitTypeId>() == utid)
			{
				AvailableUnitsMenu.SetItemChecked(i, true);
			}
		}
	}

	public void RemoveFromAvailableUnits(UnitTypeId utid)
	{
		Debug.Assert(m_AvailableUnits.Contains(utid), $"Removing unit {utid} even tho it's not even there");
		m_AvailableUnits.Remove(utid);

		for (var i = 0; i < AvailableUnitsMenu.ItemCount; ++i)
		{
			if (AvailableUnitsMenu.GetItemMetadata(i).As<UnitTypeId>() == utid)
			{
				AvailableUnitsMenu.SetItemChecked(i, false);
			}
		}
	}

	public void RemoveAllAvailableUnits()
	{
		m_AvailableUnits.Clear();
		for (var i = 0; i < AvailableUnitsMenu.ItemCount; ++i)
		{
			AvailableUnitsMenu.SetItemChecked(i, false);
		}
	}

	public bool IsVerified() => m_bVerified;

	public void SetVerified(bool bVerified)
	{
		m_bVerified = bVerified;
		UpdateVerificationLabel();
	}

	/// <summary>
	/// Checks if the unit is restricted editor-wise, the <paramref name="bConsiderMode"/> flag makes it return false
	/// always when we are in <see cref="EditorMode.Making"/> mode.
	/// </summary>
	public bool IsUnitRestricted(Unit u, bool bConsiderMode = false) =>
		!(bConsiderMode && GetMode() is EditorMode.Making)
		&& m_UnitRestrs.ContainsKey(u);
	public UnitRestriction GetUnitRestrictions(Unit u) => m_UnitRestrs.TryGetValue(u, out var r) ? r : new();
	public bool CanUnitBeMovedByUser(Unit u, bool bConsiderMode = false) =>
		bConsiderMode && GetMode() is EditorMode.Making
		|| !m_UnitRestrs.TryGetValue(u, out var r)
		|| r.CanMove;
	public bool CanUnitBeDeletedByUser(Unit u, bool bConsiderMode = false) =>
		bConsiderMode && GetMode() is EditorMode.Making
		|| !m_UnitRestrs.TryGetValue(u, out var r)
		|| r.CanDelete;

	public void SetUnitMovableByUser(Unit u, bool bMovable) =>
		SetUnitRestrictions(u, new(CanMove: bMovable, CanDelete: CanUnitBeDeletedByUser(u)));

	public void SetUnitDeletableByUser(Unit u, bool bDeletable) =>
		SetUnitRestrictions(u, new(CanDelete: bDeletable, CanMove: CanUnitBeMovedByUser(u)));

	public void SetUnitRestrictions(Unit u, UnitRestriction r)
	{
		if (r.CanDelete is true && r.CanMove is true)
		{
			RemoveAllRestrictionsFromUnit(u);
			return;
		}

		if (!m_UnitRestrs.TryAdd(u, r))
		{
			m_UnitRestrs[u] = r;
		}
		else
		{
			u.Sprite.Modulate *= UnitRestrTaintColor;
		}
	}

	public void RemoveAllRestrictionsFromUnit(Unit u)
	{
		if (m_UnitRestrs.Remove(u))
		{
			u.Sprite.Modulate /= UnitRestrTaintColor;
		}
	}


	#endregion .Dev Specific
	#region .Serialization

	public string GenerateHashFromState() =>
		Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(UniMan.SerializeToElement())))[..16];

	public bool SaveLevelItself()
	{
		Debug.Assert(GetMode() is EditorMode.Making);
		if (!SaveManager.SaveInternalLevelToDisk(this))
		{
			return false;
		}
		SaveManager.StatReg.SetVerified(LevId, IsVerified());
		SaveManager.StatReg.SetHash(LevId, GenerateHashFromState());
		return SaveManager.StatReg.SaveToDisk();
	}

	public bool SaveSolution()
	{
		Debug.Assert(GetMode() is EditorMode.Solving);
		if (!SaveManager.SaveSolutionToDisk(this))
		{
			return false;
		}

		var bWin = IsVerified();
		SaveManager.DynReg.SetSlotPassed(LevId, SlotIndex, bWin);
		if (bWin) { SaveManager.DynReg.SetPassedOnceBefore(LevId, true); }
		return SaveManager.DynReg.SaveToDisk();
	}

	public string Serialize() => Serializer.Serialize(GenerateSerializationData());
	public JsonElement SerializeToElement() => Serializer.SerializeToElement(GenerateSerializationData());

	public LevelSerializationData GenerateSerializationData() => new()
	{
		Hash = GenerateHashFromState(),
		Version = SaveManager.CurrentVersion,
		LevId = LevId,
		Name = LevelName,
		IsVerified = IsVerified(),
		AvailableUnits = m_AvailableUnits,
		WorldElem = World.SerializeToElement(),
		UniManElem = UniMan.SerializeToElement(),
		UnitRestrs = [.. m_UnitRestrs.Select((el, _) => new UnitRestrictionSerializationInfo(el.Key.GLocation, el.Value))],
	};

	public void Deserialize(string lvInfoStr) =>
		DeserializeImpl(Debug.AsNonNull(Serializer.Deserialize<LevelSerializationData>(lvInfoStr)));

	public void Deserialize(JsonElement elem) =>
		DeserializeImpl(Debug.AsNonNull(Serializer.Deserialize<LevelSerializationData>(elem)));

	private void DeserializeImpl(LevelSerializationData data)
	{
		Debug.PrintVerbose($"Deserializing internal level...");
		World.DeserializeAfterReady(data.WorldElem);
		UniMan.Deserialize(data.UniManElem);
		DeserializeRestrictedUnits(data.UnitRestrs);
		DeserializeAvailableUnits(data);
		SetVerified(data.IsVerified);
		SetLevelId(data.LevId);
		SetLevelName(data.Name);
	}

	public string SerializeSolution() => Serializer.Serialize(GenerateSolutionSerializationData());
	public JsonElement SerializeProgressToElement() => Serializer.SerializeToElement(GenerateSolutionSerializationData());

	public LevelProgressSerializationData GenerateSolutionSerializationData() => new()
	{
		Version = SaveManager.CurrentVersion,
		LevId = LevId,
		SlotIndex = SlotIndex,
		Hash = SaveManager.StatReg.GetHash(LevId),
		IsPassed = IsVerified(),
		WorldElem = World.SerializeToElement(),
		UniManElem = UniMan.SerializeToElement(),
		UnitRestrs = [.. m_UnitRestrs.Select((el, _) => new UnitRestrictionSerializationInfo(el.Key.GLocation, el.Value))],
	};

	public void DeserializeSolution(string progressInfoStr) =>
		DeserializeSolutionImpl(Debug.AsNonNull(Serializer.Deserialize<LevelProgressSerializationData>(progressInfoStr)));

	public void DeserializeSolution(JsonElement elem) =>
		DeserializeSolutionImpl(Debug.AsNonNull(Serializer.Deserialize<LevelProgressSerializationData>(elem)));

	private void DeserializeSolutionImpl(LevelProgressSerializationData data)
	{
		Debug.PrintVerbose("Deserializing level progress...");
		if (data.Hash != SaveManager.StatReg.GetHash(data.LevId))
		{
			Debug.PrintError("Hash mismatch, progress is of a different version of the level");
			throw new JsonException("Hash mismatch, progress is of a different version of the level");
		}
		World.DeserializeAfterReady(data.WorldElem);
		UniMan.Deserialize(data.UniManElem);
		DeserializeRestrictedUnits(data.UnitRestrs);
		SetSlotIndex(data.SlotIndex);
		SetVerified(data.IsPassed);
		// SetLevelName(progress.Name);	// Not needed.
	}

	private void DeserializeRestrictedUnits(IEnumerable<UnitRestrictionSerializationInfo> restData)
	{
		Debug.Assert(m_UnitRestrs.Count is 0);
		foreach (var (gloc, r) in restData)
		{
			SetUnitRestrictions(Debug.AsNonNull(UniMan.GetUnit(gloc)), r);
		}
	}

	private void DeserializeAvailableUnits(LevelSerializationData data)
	{
		Debug.Assert(m_AvailableUnits.Count is 0);
		foreach (var au in data.AvailableUnits) { AddToAvailableUnits(au); }
	}

	#endregion // .Serialization
	#region .Godot Overrides


	public override void _UnhandledInput(Godot.InputEvent ev)
	{
		if (InputManager.IsActionPressed(ev, InputManager.Names.UIUndo))
		{
			if (GetState().CanDoCtrlZ())
			{
				if (!UndoMan.IsEmpty())
				{
					UndoMan.PopLastUndo();
				}
			}
		}

		GetState().OnUnhandledInput(ev);
	}

	public override void _Process(double dt)
	{
		GetState().OnProcess(dt);
	}

	#endregion // .Godot Overrides
	#region .Signal Handlers

	private void OnTopMenuBar_Save()
	{
		Debug.Assert(GetMode() is EditorMode.Making);
		if (!SaveLevelItself())
		{
			throw new CriticalException("Save failed");
		}
	}

	private void OnTopMenuBar_SaveAs()
	{
		Debug.Assert(GetMode() is EditorMode.Making);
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

			if (!SaveLevelItself())
			{
				throw new CriticalException("Save failed");
			}

			LevelName = System.IO.Path.GetFileNameWithoutExtension(path);
			dial.QueueFree();
		};
		dial.Canceled += dial.QueueFree;
		dial.PopupCenteredRatio(0.7f);
	}

	private void OnTopMenuBar_Back()
	{
		Debug.Assert(GetMode() is EditorMode.Making);
		SceneManager.MoveToEditorSelectMenu();
	}

	private void OnPlayButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving or EditorMode.Testing);
		Debug.Assert(GetState() is ISimulationState);
		var simState = (ISimulationState)GetState();
		simState.OnPlayButtPressed();
	}

	private void OnHaltButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving or EditorMode.Testing);
		Debug.Assert(GetState() is ISimulationState);
		var simState = (ISimulationState)GetState();
		simState.OnHaltButtPressed();
	}

	private void OnDebugButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving or EditorMode.Testing);
		Debug.Assert(GetState() is ISimulationState);
		var simState = (ISimulationState)GetState();
		simState.OnDebugButtPressed();
	}

	private void OnPlayTestButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Making);
		if (!SaveLevelItself())
		{
			throw new CriticalException("Save failed");
		}
		SwitchToTestInterface();
	}

	private void OnBackToEdittingButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Testing);
		SwitchToDevInterface();
		if (!SaveManager.LoadInternalLevelFromDisk(this))
		{
			throw new CriticalException("SaveManager.LoadInternalLevelForEdittingFromDisk failed");
		}
	}

	private void OnCornerMenuButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving);
		DialPanel.Show();
	}

	private void OnMenuSaveButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving);
		_ = SaveSolution();
	}

	private void OnMenuOptionsButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving);
		Debug.PrintWarning("Options are not there yet");
	}

	private void OnMenuBackButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving);
		_ = SaveSolution();
		Debug.PrintVerbose("Moving back to play select menu...");
		SceneManager.MoveToPlaySelectMenu();
	}

	private void OnMenuQuitButt_Pressed()
	{
		Debug.Assert(GetMode() is EditorMode.Solving);
		_ = SaveSolution();
		Debug.PrintVerbose("Quiting the game...");
		SceneManager.QuitGame();
	}


	private void OnSpeedSlider_ValueChanged(double newVal)
	{
		Simy.Clock.SetTickRate((float)newVal);
		TickSpeedLabel.Text = $"{Simy.Clock.GetTickRate()} tick/s";
	}

	private void OnUnitPicker_Pressed(Godot.BaseButton baseButt)
	{
		Debug.Assert(baseButt is Godot.Button);
		var butt = (UnitPickerButt)baseButt;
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

	public void Reset()
	{
		RemoveAllAvailableUnits();
		World.Clear();
		Simy.Reset();
	}

	private void SyncButtStates()
	{
		GetState().SyncButtStates();
	}

	private void OnSimulationStart()
	{
		Debug.Assert(m_CurrState is ESIdle);
		Debug.Assert(GetMode() is EditorMode.Testing or EditorMode.Solving);
		SetState(Simy.IsDebugging() ? new ESDebug(this) : new ESPlay(this));
		UpdateTickCountLabel();
	}

	private void OnSimulationEnd(bool bWin)
	{
		Debug.Assert(m_CurrState is ISimulationState);
		switch (m_Mode)
		{
			case EditorMode.Making:
				throw new InvalidProgramException();

			case EditorMode.Testing:
				if (bWin)
				{
					SwitchToDevInterface();

					// Load the actual level first
					if (!SaveManager.LoadInternalLevelFromDisk(this, null))
					{
						throw new CriticalException("SaveManager.LoadInternalLevelForEdittingFromDisk failed");
					}

					// Update
					SetVerified(true);

					// Save the new info.
					if (!SaveLevelItself())
					{
						throw new CriticalException("Save failed");
					}
				}
				break;

			case EditorMode.Solving:
				SetVerified(bWin);
				// Save new info (the fact that the level is passed or not)
				_ = SaveSolution();
				break;

			default:
				throw new NotImplementedException($"New {nameof(EditorMode)}?");
		}

		SetState(new ESIdle(this));
	}

	private void OnSimulationTickEnded()
	{
		UpdateTickCountLabel();
	}

	private EditorState GetState() => m_CurrState;

	private void SetState(EditorState newState, bool bForce = false)
	{
		if (bForce || newState.GetType() != m_CurrState.GetType())
		{
			m_CurrState.OnSwitchTo(newState);
			m_CurrState = newState;
			m_CurrState.OnSwitchFrom(newState);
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

	private void SetFileMenuVisibility(bool bVisible)
	{
		TopMenuBar.SetMenuHidden(0, !bVisible);
		TopMenuBar.QueueRedraw();
	}

	private void SetEditMenuVisibility(bool bVisible)
	{
		TopMenuBar.SetMenuHidden(1, !bVisible);
		TopMenuBar.QueueRedraw();
	}

	private void SetSelectionMenuVisibility(bool bVisible)
	{
		TopMenuBar.SetMenuHidden(2, !bVisible);
		TopMenuBar.QueueRedraw();
	}

	#endregion .Misc
	#region .Inner Classes
	#region .States

	private abstract class EditorState(LevelEditor parent)
	{
		protected WorldPanel World => Ed.World;
		protected LevelEditor Ed { get; } = parent;

		public abstract void SyncButtStates();
		public abstract void OnUnhandledInput(Godot.InputEvent ev);

		public virtual void OnProcess(double dt) { }

		/// <summary>
		/// Called just before switching away to <paramref name="newState"/>.
		/// </summary>
		public virtual void OnSwitchTo(EditorState newState) { }

		/// <summary>
		/// Called just after switch away from <paramref name="oldState"/>.
		/// </summary>
		public virtual void OnSwitchFrom(EditorState oldState) { }

		public virtual bool CanDoCtrlZ() => false;

		protected void HideEverythingForButtSync()
		{
			// Hide everything first.
			// I could elemenate the extra marshalling by using in-between booleans but who cares bruh, this only
			// happens once in a while.
			Ed.PlayButt.Disabled = true;
			Ed.HaltButt.Disabled = true;
			Ed.DebugButt.Disabled = true;
			Ed.PlayHBox.Hide();
			Ed.ToolsHBox.Hide();
			Ed.CursorLabel.Hide();
			Ed.CursorSprite?.Hide();
			Ed.UnitPlacerPanel.Hide();
		}

		protected void SwitchTo(EditorState newState)
		{
			Ed.SetState(newState);
		}

		protected void SetCursorShape(Godot.Control.CursorShape newShape)
		{
			Ed.World.MouseDefaultCursorShape = newShape;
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

	private class ESIdle(LevelEditor parent) : EditorState(parent), ISimulationState
	{
		public SelectionManager SelePanel => Ed.SeleMan;

		public override bool CanDoCtrlZ() => true;

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				switch (Ed.UniMan.GetUnit(World.GetMouseGridLocation()))
				{
					case UNUpdater updater:
						MakePopup([("2x", 0), ("x+1", 1), ("x-1", 2), ("-x", 3)], id =>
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
						MakePopup([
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
						MakePopup([
							(slid.IsLocked() ? "Unlock" : "Lock", 0),
							(Ed.UniMan.GetExtension(slid) is not UnitManager.UEConnector ? "Connect" : null, 1),
							(Ed.UniMan.GetExtension(slid) is not UnitManager.UEDirectionToggle ? "Make toggle" : null, 2),
							(Ed.UniMan.GetExtension(slid) is not UnitManager.UERuntimeLock ? "Make lock" : null, 3),
							(Ed.UniMan.GetExtension(slid) is { } ext ? $"Detach {ext.GetType().Name}" : null, 4),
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
										SwitchTo(new ESConnectingUEConnector(Ed, slid));
										break;

									case 2: // Toggle
										Ed.UniMan.DetachExtensionFrom(slid);
										Ed.UniMan.AttachExtension(
											new UnitManager.UEDirectionToggle(slid, UnitManager.UEDirectionToggle.Kind.CounterClockwise));
										break;

									case 3: // RuntimeLock
										Ed.UniMan.DetachExtensionFrom(slid);
										Ed.UniMan.AttachExtension(new UnitManager.UERuntimeLock(slid));
										break;

									case 4: // Detaching
										Ed.UniMan.DetachExtensionFrom(slid);
										break;

									default:
										throw new NotImplementedException();
								}
							}
						);
						break;

					case UNBranch branch:
						MakePopup([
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
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdUnitPick))
			{
				if (Ed.UniMan.GetUnit(World.GetMouseGridLocation()) is { } u)
				{
					var id = UnitManager.MakeTypeId(u.GetType());
					foreach (var child in Ed.UnitPickerGrid.GetChildren())
					{
						if (child is UnitPickerButt butt && butt.UTId == id)
						{
							butt.ButtonPressed = true;
							break;
						}
					}
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdDelete))
			{
				SwitchTo(new ESDeleting(Ed));
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdSelect))
			{
				SwitchTo(new ESSelectingRegion(Ed));
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.PlayButt.Disabled = false;
			Ed.DebugButt.Disabled = false;
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
		}

		public void OnDebugButtPressed()
		{
			Ed.Simy.StartAndPause();
			SwitchTo(new ESDebug(Ed));
		}

		public void OnHaltButtPressed()
		{
			throw new InvalidProgramException();
		}

		public void OnPlayButtPressed()
		{
			Ed.Simy.Start();
		}

		private void MakePopup(IEnumerable<(string?, int)> items, Action<int> pressFunc)
		{ // TODO: Reuse the same instance!
			var men = new Godot.PopupMenu();
			foreach (var (name, id) in items)
			{
				if (!string.IsNullOrEmpty(name))
				{
					men.AddItem(name, id);
				}
			}

			men.IdPressed += id => pressFunc((int)id);
			men.PopupHide += () =>
			{
				men.GetParent().RemoveChild(men);
				men.QueueFree();
			};
			Ed.AddChild(men);
			men.Position = (Vector2I)Ed.GetViewport().GetMousePosition();
			men.Popup();
		}
	}

	private class ESDeleting : EditorState
	{
		public ESDeleting(LevelEditor parent) : base(parent)
		{
			Ed.UndoMan.BeginNewGroup();
			SetCursorShape(Godot.Control.CursorShape.Forbidden);
		}

		public override void OnSwitchTo(EditorState newState)
		{
			SetCursorShape(Ed.m_DefaultCursorShape);
		}

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (InputManager.IsActionReleased(ev, InputManager.Names.EdDelete))
			{
				Ed.UndoMan.EndGroup();
				SwitchTo(new ESIdle(Ed));
			}
		}

		public override void OnProcess(double dt)
		{
			var mgloc = World.GetMouseGridLocation();
			if (Ed.UniMan.GetUnit(mgloc) is { } u && Ed.CanUnitBeDeletedByUser(u, true))
			{
				Ed.UndoMan.PushToLastExec(new EOUnitDeletion(mgloc));
			}
		}

		public override void SyncButtStates()
		{
			/// Inherits what's in <see cref="ESIdle.SyncButtStates"/>.
		}
	}

	private class ESSelectingRegion : EditorState
	{
		public SelectionManager SeleMan => Ed.SeleMan;

		public ESSelectingRegion(LevelEditor parent) : base(parent)
		{
			SeleMan.BeginRegionSelection();
		}

		public override void OnSwitchTo(EditorState newState)
		{
			SeleMan.SelePan.Hide();
		}

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (InputManager.IsActionReleased(ev, InputManager.Names.EdSelect))
			{
				SeleMan.EndRegionSelection();
				if (SeleMan.SelectedUnits.Count > 0)
				{
					SwitchTo(new ESSelectionMode(Ed));
				}
				else
				{
					SwitchTo(new ESIdle(Ed));
				}
			}
		}

		public override void SyncButtStates()
		{
			// Inherits what's in ESIdle
		}

		public override void OnProcess(double dt)
		{
			SeleMan.ProcessFrameForRegionSelection(dt);
		}
	}

	private class ESSelectionMode(LevelEditor parent) : EditorState(parent)
	{
		public SelectionManager SeleMan => Ed.SeleMan;

		private bool m_bDragging = false;
		private bool m_bValidPlacement = false; // Units can sit here.

		/// <summary>
		/// <c>Panel gloc - Mouse gloc</c> when dragging started.
		/// </summary>
		private Vector2I m_DragOffset;

		/// <summary>
		/// The panel's gloc when the mouse started dragging. Has to be stored sparately because the mouse desyncs
		/// with the panel when it goes out of bounds since the selection is clamped to the world.
		/// </summary>
		private Vector2I m_DragBeginGL;

		public override void OnSwitchFrom(EditorState oldState)
		{
			SeleMan.SetHighlightsVisibility(true);
			Ed.SetSelectionMenuVisibility(true);
		}

		public override void OnSwitchTo(EditorState newState)
		{
			SeleMan.SetHighlightsVisibility(false);
			Ed.SetSelectionMenuVisibility(false);
		}

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.EdCancelSelection))
			{
				SwitchTo(new ESIdle(Ed));
				Debug.PrintVerbose("Cancelled selection");
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdSelect))
			{
				var mgloc = World.GetMouseGridLocation();
				if (Ed.UniMan.GetUnit(mgloc) is { } u && !SeleMan.IsUnitSelected(u))
				{
					if (!SeleMan.AddUnitToSelection(u))
					{
						Debug.PrintVerbose($"Tried to select unit at {u.GLocation} which can't be selected");
					}
				}
			}
			else if (InputManager.IsAction(ev, InputManager.Names.LeftClick))
			{
				if (ev.IsPressed())
				{
					var mgloc = World.GetMouseGridLocation();
					if (SeleMan.SelectedUnits.Any(u => u.IsWithin(mgloc) && Ed.CanUnitBeMovedByUser(u, true)))
					{
						m_bDragging = true;
						SeleMan.FilterSelectedUnits(u => Ed.CanUnitBeMovedByUser(u, true));
						SetCursorShape(Godot.Control.CursorShape.Move);
						m_DragBeginGL = SeleMan.Overlay.GL;
						m_DragOffset = m_DragBeginGL - mgloc;
						Debug.PrintVerbose($"Started dragging at {mgloc}");
						foreach (var u in SeleMan.SelectedUnits) { u.Deconstruct(); }
					}
				}
				else if (ev.IsReleased())
				{
					if (m_bDragging)
					{
						foreach (var u in SeleMan.SelectedUnits) { u.Construct(); }
						SetCursorShape(Ed.m_DefaultCursorShape);
						Debug.PrintVerbose("Stopped dragging");
						if (m_bValidPlacement)
						{
							Ed.UndoMan.BeginNewGroup();
							var offset = SeleMan.Overlay.GL - m_DragBeginGL;
							Ed.UndoMan.PushToLastExec(
								new EOUnitMove(SeleMan.SelectedUnits.Select(u => (u.GLocation, u.GLocation + offset))));
							Ed.UndoMan.EndGroup();
						}
						else
						{
							SeleMan.Overlay.SetGL(m_DragBeginGL);
							SetValidPlacement(true);
						}
						m_bDragging = false;
						SeleMan.SelePan.QueueRedraw();
					}
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdDeleteSelection))
			{
				Ed.UndoMan.BeginNewGroup();
				foreach (var u in SeleMan.SelectedUnits)
				{
					if (Ed.CanUnitBeDeletedByUser(u, true))
					{
						Ed.UndoMan.PushToLastExec(new EOUnitDeletion(u.GLocation));
					}
				}
				Ed.UndoMan.EndGroup();
				SwitchTo(new ESIdle(Ed));
			}
		}

		public override void OnProcess(double dt)
		{
			if (m_bDragging)
			{
				var umclampedGL = World.GetMouseGridLocation() + m_DragOffset;
				var potGL = umclampedGL.Clamp(Vector2I.Zero, World.Dimensions - Vector2I.One);
				if (potGL != SeleMan.SelePan.GL)
				{
					ValidatePlacement(potGL);
					SeleMan.Overlay.SetGL(potGL);
				}
			}
		}

		private void ValidatePlacement(Vector2I potGL)
		{
			var offset = potGL - m_DragBeginGL;
			SetValidPlacement(SeleMan.SelectedUnits.All(u => u.CanFitIn(u.GLocation + offset)));
		}

		private void SetValidPlacement(bool bValid, bool bForce = false)
		{
			if (bForce || bValid != m_bValidPlacement)
			{
				m_bValidPlacement = bValid;
				SeleMan.Overlay.SetColorBasedOnValidity(bValid);
			}
		}

		public override void SyncButtStates()
		{
			// Inherits what's in ESIdle
		}
	}

	private class ESPlacingUnit(LevelEditor parent, UnitTypeId uid) : EditorState(parent)
	{
		public Godot.Label CursorLabel => Ed.CursorLabel;
		public Godot.Sprite2D CursorSprite => Ed.CursorSprite;
		public UniPlacement Placement = new(parent, uid);

		/// <summary>
		/// Used to group placings together.
		/// </summary>
		private bool m_bPlacing = false;

		public override bool CanDoCtrlZ() => !m_bPlacing;

		public override void OnSwitchTo(EditorState newState)
		{
			SetCursorShape(Ed.m_DefaultCursorShape);
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				SwitchTo(new ESIdle(Ed));
				UnitPickerButt.ButtGroup.GetPressedButton().ButtonPressed = false;
			}
			else if (InputManager.IsAction(ev, InputManager.Names.LeftClick))
			{
				if (ev.IsPressed())
				{
					m_bPlacing = true;
					Ed.UndoMan.BeginNewGroup();
				}
				else if (ev.IsReleased())
				{
					m_bPlacing = false;
					Ed.UndoMan.EndGroup();
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdRotate))
			{
				Placement.Rotate();
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
			CursorSprite.Show();
		}

		public override void OnProcess(double dt)
		{
			if (m_bPlacing) // Holding down the key and spamming the unit.
			{
				var mgloc = World.GetMouseGridLocation();
				if (Unit.CanFitIn(World, mgloc, Placement.Dims, Placement.Dir))
				{
					var butt = (UnitPickerButt)UnitPickerButt.ButtGroup.GetPressedButton();
					switch (Ed.GetMode())
					{
						case EditorMode.Making:
							Ed.UndoMan.PushToLastExec(
								new EOUnitPlacement(butt.UTId, mgloc, Placement.Dir, new(CanDelete: false, CanMove: false)));
							break;

						case EditorMode.Testing:
						case EditorMode.Solving:
							Ed.UndoMan.PushToLastExec(new EOUnitPlacement(butt.UTId, mgloc, Placement.Dir, new()));
							break;

						default:
							throw new InvalidProgramException();
					}
				}
			}

			Placement.OnProcess(dt);
		}
	}

	// TODO: add an editor operation type for this!
	private class ESConnectingUEConnector : EditorState
	{
		public readonly Unit ConnectorUnit;
		public Godot.Label CursorLabel => Ed.CursorLabel;

		public ESConnectingUEConnector(LevelEditor parent, Unit connectorUnit) : base(parent)
		{
			ConnectorUnit = connectorUnit;
			CursorLabel.Text = "Connecting...";
		}

		public override void OnProcess(double dt)
		{
			CursorLabel.Position = Ed.GetLocalMousePosition() + Vector2.One * 50;
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.LeftClick))
			{
				if (Ed.UniMan.GetUnit(World.GetMouseGridLocation()) is UNSlider tgtSlid)
				{
					if (tgtSlid == ConnectorUnit)
					{
						Debug.PrintVerbose("Hit the connecting slider bruh...");
					}
					else
					{
						var connSlid = (UNSlider)ConnectorUnit;
						Ed.UniMan.DetachExtensionFrom(connSlid);
						Ed.UniMan.AttachExtension(new UnitManager.UEConnector(connSlid, tgtSlid));
						Debug.PrintVerbose($"Connected slider on {connSlid!.GLocation} to the one on {tgtSlid.GLocation}");
						SwitchTo(new ESIdle(Ed));
					}
				}
				else
				{
					Debug.PrintVerbose("Hit nothing and cancelled anyway");
					SwitchTo(new ESIdle(Ed));
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				Debug.PrintVerbose("Lock cancelled");
				SwitchTo(new ESIdle(Ed));
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
			Ed.CursorLabel.Show();
		}
	}

	// TODO: add an editor operation type for this!
	private class ESPlacingMatchingTeleOutput : EditorState
	{
		public readonly UNSlider MatchingInput;
		public Godot.Label CursorLabel => Ed.CursorLabel;
		public Godot.Sprite2D CursorSprite => Ed.CursorSprite;
		public UniPlacement Placement;

		public ESPlacingMatchingTeleOutput(LevelEditor parent, UNSlider teleIn) : base(parent)
		{
			MatchingInput = teleIn;
			Placement = new(parent, UnitTypeId.Slider) { Prefix = "Out: " };
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.LeftClick))
			{
				var mgloc = World.GetMouseGridLocation();
				if (Unit.CanFitIn(World, mgloc, Vector2I.One, Direction.East))
				{
					var teleOut = Ed.UniMan.PlaceSlider(mgloc, Placement.Dir, 1);
					Ed.UniMan.AttachExtension(new UnitManager.UETeleporter(MatchingInput, teleOut, 2));
					SwitchTo(new ESPlacingUnit(Ed, UnitTypeId.Slider));
				}
				else
				{
					Debug.PrintVerbose("Nope, doesn't fit");
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				Ed.UniMan.DeleteUnit(MatchingInput);
				Debug.PrintVerbose("Cancelled");
				SwitchTo(new ESPlacingUnit(Ed, UnitTypeId.Slider));
			}
			if (InputManager.IsActionPressed(ev, InputManager.Names.EdRotate))
			{
				Placement.Rotate();
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
			Ed.CursorLabel.Show();
			Ed.CursorSprite.Show();
		}

		public override void OnProcess(double dt)
		{
			Placement.OnProcess(dt);
		}
	}

	private class ESMoveTool : EditorState
	{
		public Godot.Label CursorLabel => Ed.CursorLabel;

		public ESMoveTool(LevelEditor parent) : base(parent)
		{
			CursorLabel.Text = nameof(ESMoveTool);
		}

		public override void OnProcess(double dt)
		{
			CursorLabel.Position = Ed.GetLocalMousePosition() + Vector2.One * 50;
		}

		public override bool CanDoCtrlZ() => true;
		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.LeftClick))
			{
				if (Ed.UniMan.GetUnit(World.GetMouseGridLocation()) is { } u)
				{
					if (Ed.GetMode() is EditorMode.Making || Ed.CanUnitBeMovedByUser(u))
					{
						u.Deconstruct();
						Debug.PrintVerbose($"Picked up a {u.GetType().Name}");
						SwitchTo(new ESPlacingMovedUnit(Ed, u));
					}
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				Debug.PrintVerbose("Cancelled move tool");
				SwitchTo(new ESIdle(Ed));
				Ed.ToolboxButtGroup.GetPressedButton().ButtonPressed = false;
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
			Ed.CursorLabel.Show();
		}
	}

	private class ESPlacingMovedUnit : EditorState
	{
		public Godot.Sprite2D CursorSprite => Ed.CursorSprite;
		public readonly Unit FloatingUnit;
		public UniPlacement Placement;

		public ESPlacingMovedUnit(LevelEditor parent, Unit movedUnit) : base(parent)
		{
			FloatingUnit = movedUnit;
			Placement = new(parent, UnitManager.TypeIdOf(movedUnit)) { Dir = movedUnit.Dir };
		}

		public override void OnSwitchTo(EditorState newState)
		{
			SetCursorShape(Ed.m_DefaultCursorShape);
		}

		public override void OnProcess(double dt)
		{
			Placement.OnProcess(dt);
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				Debug.PrintVerbose("Cancelled moving.");
				FloatingUnit.Construct(); // Where it originally was.
																	// CursorLabel.Text = nameof(ESMoveTool);
				SwitchTo(new ESMoveTool(Ed));
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.LeftClick))
			{
				var mousePos = Ed.GetLocalMousePosition();
				if (World.GetWorldRect().HasPoint(mousePos))
				{
					var mgloc = World.GetMouseGridLocation();
					if (FloatingUnit.CanFitIn(mgloc))
					{
						Debug.PrintVerbose($"Moved a {FloatingUnit.GetType().Name} from {FloatingUnit.GLocation} to {mgloc}");
						FloatingUnit.Construct(); // Where it originally was, the operation requires it constructed.
						Ed.UndoMan.BeginNewGroup();
						Ed.UndoMan.PushToLastExec(new EOUnitMove([(FloatingUnit.GLocation, mgloc)]));
						if (Placement.Dir != FloatingUnit.Dir)
						{
							Ed.UndoMan.PushToLastExec(new EOUnitSetDirection(mgloc, Placement.Dir));
						}
						Ed.UndoMan.EndGroup();
						SwitchTo(new ESMoveTool(Ed));
					}
					else
					{
						Debug.PrintVerbose("Nope, doesn't fit.");
					}
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdRotate))
			{
				Placement.Rotate();
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
			Ed.CursorSprite.Show();
		}
	}

	private class ESRotationTool(LevelEditor parent) : EditorState(parent)
	{
		public override bool CanDoCtrlZ() => true;

		public override void OnSwitchTo(EditorState newState)
		{
			SetCursorShape(Ed.m_DefaultCursorShape);
		}

		public override void OnUnhandledInput(Godot.InputEvent ev)
		{
			if (InputManager.IsActionPressed(ev, InputManager.Names.EdRotationToolNorm))
			{
				if (Ed.UniMan.GetUnit(World.GetMouseGridLocation()) is { } u)
				{
					if (GetUnitInfoForEditor(UnitManager.TypeIdOf(u)).CanFaceAllDirs)
					{
						Debug.PrintVerbose($"Rotated a {u.GetType().Name} by 90 degrees");
						Ed.UndoMan.BeginNewGroup();
						Ed.UndoMan.PushToLastExec(new EOUnitSetDirection(u.GLocation, u.Dir.Rotate90()));
						Ed.UndoMan.EndGroup();
					}
					else
					{
						Debug.PrintVerbose($"Flipped a {u.GetType().Name}");
						Ed.UndoMan.BeginNewGroup();
						Ed.UndoMan.PushToLastExec(new EOUnitSetDirection(u.GLocation, u.Dir.Invert()));
						Ed.UndoMan.EndGroup();
					}
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.EdRotationToolAlt))
			{
				if (Ed.UniMan.GetUnit(World.GetMouseGridLocation()) is { } u)
				{
					if (GetUnitInfoForEditor(UnitManager.TypeIdOf(u)).CanFaceAllDirs)
					{
						Debug.PrintVerbose($"Rotated a {u.GetType().Name} by -90 degrees");
						Ed.UndoMan.BeginNewGroup();
						Ed.UndoMan.PushToLastExec(new EOUnitSetDirection(u.GLocation, u.Dir.Rotate270()));
						Ed.UndoMan.EndGroup();
					}
					else
					{
						Debug.PrintVerbose($"Flipped a {u.GetType().Name}");
						Ed.UndoMan.BeginNewGroup();
						Ed.UndoMan.PushToLastExec(new EOUnitSetDirection(u.GLocation, u.Dir.Invert()));
						Ed.UndoMan.EndGroup();
					}
				}
			}
			else if (InputManager.IsActionPressed(ev, InputManager.Names.RightClick))
			{
				Debug.PrintVerbose("Cancelled rotation tool");
				SwitchTo(new ESIdle(Ed));
				Ed.ToolboxButtGroup.GetPressedButton().ButtonPressed = false;
			}
		}

		public override void OnProcess(double dt)
		{
			if (Ed.UniMan.GetUnit(World.GetMouseGridLocation()) is { } u)
			{
				var editInfo = LevelEditor.GetUnitInfoForEditor(UnitManager.TypeIdOf(u));
				SetCursorShape(editInfo.CanFaceAllDirs ? Control.CursorShape.Bdiagsize : Control.CursorShape.Hsize);
			}
			else SetCursorShape(Ed.m_DefaultCursorShape);
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.ToolsHBox.Show();
			Ed.UnitPlacerPanel.Show();
		}
	}

	private class ESPlay(LevelEditor parent) : EditorState(parent), ISimulationState
	{
		public override void OnUnhandledInput(Godot.InputEvent ev) { }
		public override void OnProcess(double dt)
		{
			Ed.Simy.DoPerFrame(dt);
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.HaltButt.Disabled = false;
			Ed.DebugButt.Disabled = false;
			Ed.PlayHBox.Show();
		}

		public void OnDebugButtPressed()
		{
			Ed.Simy.Pause();
			SwitchTo(new ESDebug(Ed));
		}

		public void OnHaltButtPressed()
		{
			Ed.Simy.Halt();
			SwitchTo(new ESIdle(Ed));
		}

		public void OnPlayButtPressed()
		{
			throw new NotImplementedException();
		}
	}

	private class ESDebug(LevelEditor parent) : EditorState(parent), ISimulationState
	{
		public override void OnUnhandledInput(Godot.InputEvent ev) { }
		public override void OnProcess(double dt)
		{
			Ed.Simy.DoPerFrame(dt);
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			Ed.PlayButt.Disabled = false;
			Ed.HaltButt.Disabled = false;
			Ed.DebugButt.Disabled = false;
			Ed.PlayHBox.Show();
		}

		public void OnDebugButtPressed()
		{
			if (!Ed.Simy.IsPaused()) // Spamming the debug key while the tick is in progress.
			{
				return;
			}

			Ed.Simy.TickOnce();
		}

		public void OnHaltButtPressed()
		{
			Ed.Simy.Halt();
			SwitchTo(new ESIdle(Ed));
		}

		public void OnPlayButtPressed()
		{
			Ed.Simy.Resume();
			SwitchTo(new ESPlay(Ed));
		}
	}

	#endregion // .States

	#region .Other

	private enum EditorMode
	{
		/// <summary>
		/// Making the level, this mode gives the most authority
		/// </summary>
		Making,
		/// <summary>
		/// Testing and verifying the made level, basically identical to <see cref="EditorMode.Solving"/>.
		/// </summary>
		Testing,
		/// <summary>
		/// Solving a level aka playing it as a user, basically identical to <see cref="EditorMode.Testing"/>.
		/// </summary>
		Solving,
	}

	private struct UniPlacement
	{
		public readonly Godot.Label CursorLabel => m_Editor.CursorLabel;
		public readonly Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public readonly WorldPanel World => m_Editor.World;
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
		private readonly LevelEditor m_Editor;
		private string m_Prefix;
		private string m_Postfix;
		private Direction m_Dir = Direction.East;

		public UniPlacement(LevelEditor parentEditor, UnitTypeId utid)
		{
			m_Prefix = string.Empty;
			m_Postfix = string.Empty;
			m_Editor = parentEditor;
			m_Info = LevelEditor.GetUnitInfoForEditor(utid);

			CursorSprite.Texture = UnitManager.GetUnitTex(utid);

			UpdateCursorLabel();
			UpdateCursorSprite();
		}

		public void Rotate()
		{
			Dir = m_Info.CanFaceAllDirs ? Dir.Rotate90() : (Dir is Direction.East ? Direction.West : Direction.East);
			UpdateCursorLabel();
			UpdateCursorSprite();
		}

		public readonly void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
			var snappedMousePos = World.GetMouseSnappedPosition();
			CursorSprite.Position = snappedMousePos + 0.5f * World.CellWidth * (Vector2)m_Info.Dims;
			var mgloc = World.GetMouseGridLocation();

			var bFits = Unit.CanFitIn(World, mgloc, m_Info.Dims, Dir);
			CursorSprite.SelfModulate = (bFits ? Godot.Colors.White : Godot.Colors.Red) * 0.7f;
			m_Editor.World.MouseDefaultCursorShape = bFits
				? Godot.Control.CursorShape.Move
				: Godot.Control.CursorShape.Forbidden;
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
				Direction.East => 0f,
				Direction.South => +0.5f * MathF.PI,
				Direction.West => MathF.PI,
				_ => throw new NotImplementedException(),
			};
		}
	}

	public struct UnitInfoForEditor()
	{
		public Vector2I Dims = Vector2I.One;
		public bool CanFaceAllDirs = false;
		public required UnitPickerButt.UnitPlacementFunc PlacementFunc;
	}

	/// <summary>
	/// All combinations are allowed except:
	/// CanDelete = true, CanMove = false<br/>
	/// So If a unit can't be moved, it can not be deleted period.
	/// </summary>
	public record struct UnitRestriction(bool CanDelete = true, bool CanMove = true)
	{
		public UnitRestriction() : this(true, true) { }
	}

	#endregion // .Other
	#endregion // .Inner Classes
}
