using System;
using System.Collections.Generic;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArFactory.Serialization;
using ArTest;
using Godot;
using Microsoft.VisualBasic;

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

	[NodePath("HUDLayer/UnitPlacerMarCon/Pan/MarCon/DevGridCon")]
	public Godot.GridContainer DevUnitPickerGrid = null!;

	[NodePath("HUDLayer/UnitPlacerMarCon/Pan/MarCon/PlayGridCon")]
	public Godot.GridContainer PlayUnitPickerGrid = null!;

	#endregion .Nodes
	#region .Non-Node Children

	public readonly Godot.Label CursorLabel = new ();
	public readonly Godot.Sprite2D CursorSprite = new();
	public readonly Godot.ButtonGroup ToolboxButtGroup = new() { AllowUnpress = true };
	/// <summary>
	/// Current used grid, wether it's the dev one (contains all types) or the play one (only contains available units). 
	/// </summary>
	public Godot.GridContainer UnitPlacerGrid = null!;

	#endregion .Non-Node Children

	public static Editor Instantiate() => SceneManager.EditorScene.Instantiate<Editor>();

	#region .Non-Static Fields

	// Publics
	public string Path => PathManager.MainLevelNameToPath(LevelName);

	public string LevelName { get; private set; } = "";
	public float DefaultTickMillis = 300.0f;
	public Simulator Simy = null!;
	public UnitManager UniMan => m_UniMan!;


	// Privates
	private EditorState m_CurrState = null!;
	private UnitManager? m_UniMan;

	// Dev specific
	private List<Unit> m_RemovableUnits = [];
	private List<UnitTypeId> m_AvailableUnits = [UnitTypeId.Slider, UnitTypeId.Updater];

	#endregion .Non-Static Fields



	#region .Editor Specific Info

	private static UnitInfoForEditor GetUnitInfoForEditor<TUnit>() where TUnit : Unit
		=> GetUnitInfoForEditor(typeof(TUnit));
	private static UnitInfoForEditor GetUnitInfoForEditor(Type tu)
	{
		Debug.Assert(tu.IsAssignableTo(typeof(Unit)));
		if (tu == typeof(UNBin))
		{
			return new() { PlacementFunc = static (um, l, d) => um.PlaceBin(l) };
		}
		else if (tu == typeof(UNDemander))
		{
			return new() { PlacementFunc = static (um, l, d) => um.PlaceDemander(l, d, [2, 4, 6, 8, 10, 12]) };
		}
		else if (tu == typeof(UNPlatform))
		{
			return new() { PlacementFunc = static (um, l, d) => um.PlacePlatform(l) };
		}
		else if (tu == typeof(UNSupplier))
		{
			return new() { PlacementFunc = static (um, l, d) => um.PlaceSupplier(l, d, 1, [1, 2, 3, 4, 5, 6]) };
		}
		else if (tu == typeof(UNUpdater))
		{
			return new() { PlacementFunc = static (um, l, d) => um.PlaceUpdater(l, d, 2, UNUpdater.UpdateType.Double) };
		}
		else if (tu == typeof(UNSlider))
		{
			return new() 
			{ 
				CanFaceAllDirs = true,
				PlacementFunc = static (um, l, d) => um.PlaceSlider(l, d, 1),
			};
		}
		else if (tu == typeof(UNBranch))
		{
			return new() 
			{
				Dims = new Vector2I(1, 2), 
				PlacementFunc = static (um, l, d) => um.PlaceBranch(l, d, 2, CmdIf.CheckType.Greater, 0),
			};
		}
		else if (tu == typeof(UNCloner))
		{
			return new() 
			{ 
				Dims = new Vector2I(1, 2), 
				PlacementFunc = static (um, l, d) => um.PlaceCloner(l, d, 2),
			};
		}
		else if (tu == typeof(UNCombiner))
		{
			return new() 
			{ 
				Dims = new Vector2I(1, 2), 
				PlacementFunc = static (um, l, d) => um.PlaceCombiner(l, d, 2, BinaryOperation.Add),
			};
		}
		else throw new NotImplementedException();
	}

	#endregion .Editor Specific Info
	#region .Init

	public Editor()
	{
	}

	public void SetupAfterReady(string lvName, bool bDev)
	{
		LevelName = lvName;
		if (!bDev)
		{
			SwitchToPlayUnitPlacer(bForce: true);
		}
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
		InitDevUnitPicker();
		InitPlayUnitPicker();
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

	private void InitDevUnitPicker()
	{
		UnitPickerButt.ButtGroup.Pressed += OnUnitPicker_Pressed;

		AddUnitToDevPicker<UNSupplier>("Supplier");
		AddUnitToDevPicker<UNSlider>("Slider");
		AddUnitToDevPicker<UNBin>("Bin");
		AddUnitToDevPicker<UNBranch>("Branch");
		AddUnitToDevPicker<UNUpdater>("Updater");
		AddUnitToDevPicker<UNDemander>("Demander");
		AddUnitToDevPicker<UNCombiner>("Combiner");
		AddUnitToDevPicker<UNCloner>("Cloner");
		AddUnitToDevPicker<UNSlider>("Teleporter")
			.OverridePlacementFunc((um, l, d) => 
			{
				var teleIn = (GetUnitInfoForEditor<UNSlider>().PlacementFunc.Invoke(um, l, d) as UNSlider)!;
				SetState(new ESPlacingMatchingTeleOutput(this, teleIn));
				return teleIn;
			});
	}

	private UnitPickerButt AddUnitToDevPicker<TUnit>(string label) where TUnit : Unit 
		=> AddUnitToDevPicker(typeof(TUnit), label);
	
	private UnitPickerButt AddUnitToDevPicker(Type tu, string label)
	{
		Debug.Assert(tu.IsAssignableTo(typeof(Unit)));

		var editInfo = GetUnitInfoForEditor(tu);
		var butt = UnitPickerButt.Instantiate();
		DevUnitPickerGrid.AddChild(butt);
		butt.SetupAfterReady(tu, label, editInfo.PlacementFunc);
		return butt;
	}

	private void InitPlayUnitPicker()
	{
		Debug.Assert(m_AvailableUnits.Count > 0, "Forgot to add available units playa");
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
		var filePM = TopMenuBar.GetNode<PopupMenu>("FilePopMen");
		filePM.AddItem("Save", 1, Godot.Key.S);
		filePM.AddItem("Save as...", 2, Godot.Key.A);
		filePM.AddItem("Back to Menu", 3, Godot.Key.Q);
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

		var editPM = TopMenuBar.GetNode<PopupMenu>("EditPopMen");
		var dimPopUp = new Godot.PopupMenu();
		editPM.AddSubmenuNodeItem("World Dimesions", dimPopUp, 1);
		editPM.IdPressed += id =>
		{
			switch (id)
			{
				case 1:
					dimPopUp.Popup();
					break;

				default:
					throw new NotImplementedException();
			}
		};

		dimPopUp.AddItem("15x10", 1);
		dimPopUp.AddItem("30x20", 2);
		dimPopUp.AddItem("60x40", 3);
		dimPopUp.IdPressed += id =>
		{
			switch (id)
			{
				case 1: World.SetDimensions(new Vector2I(15, 10)); break;
				case 2: World.SetDimensions(new Vector2I(30, 20)); break;
				case 3: World.SetDimensions(new Vector2I(60, 40)); break;
				default: throw new NotImplementedException();
			}
		};
	}

	#endregion // Init
	#region .Dev Specific

	public void SetLevelName(string newName)
	{
		LevelName = newName;
	}

	public bool IsDevUnitPlacerShown() => UnitPlacerGrid == DevUnitPickerGrid;
	public bool IsDevInterfaceShown() => IsDevUnitPlacerShown();

	public void SwitchToDevUnitPlacer(bool bForce = false)
	{
		if (bForce || UnitPlacerGrid != DevUnitPickerGrid)
		{
			UnitPlacerGrid = DevUnitPickerGrid;
			MoveChildrenBtweenUnitPickers(PlayUnitPickerGrid, DevUnitPickerGrid, _ => true);
		}
	}

	public void SwitchToPlayUnitPlacer(bool bForce = false)
	{
		if (bForce || UnitPlacerGrid != PlayUnitPickerGrid)
		{
			UnitPlacerGrid = PlayUnitPickerGrid;
			MoveChildrenBtweenUnitPickers(DevUnitPickerGrid, PlayUnitPickerGrid, m_AvailableUnits.Contains);
		}
	}

	public void ToggleUnitPlacer()
	{
		if (IsDevUnitPlacerShown())
		{
			SwitchToPlayUnitPlacer();
		}
		else
		{
			SwitchToDevUnitPlacer();
		}
	}

	public void SwitchToDevInterface(bool bForce = false)
	{
		if (bForce || !IsDevInterfaceShown())
		{
			SwitchToDevUnitPlacer(bForce: bForce);
			PlayControlsPan.Hide();
			PlayTestButt.Show();
			BackToEdittingButt.Hide();
		}
	}

	public void SwitchToPlayInterface(bool bForce = false)
	{
		if (bForce || IsDevInterfaceShown())
		{
			SwitchToPlayUnitPlacer(bForce: bForce);
			PlayControlsPan.Show();
			BackToEdittingButt.Show();
			PlayTestButt.Hide();
		}
	}

	public void ToggleDevAndPlayInterface()
	{
		if (IsDevInterfaceShown())
		{
			SwitchToPlayInterface();
		}
		else
		{
			SwitchToDevInterface();
		}
	}

	public void MarkUnitAsRemoveable(Unit unit)
	{
		throw new NotImplementedException();
	}

	private void MoveChildrenBtweenUnitPickers(
		Godot.GridContainer from, Godot.GridContainer to, Predicate<UnitTypeId> condFunc)
	{
		from.Hide();
		to.Show();
		// var types = from.GetChildren()
		// 	.Where(ch => ch is UnitPickerButt)
		// 	.Select(ch => (ch as UnitPickerButt)!.UnitType)
		// 	.ToList();
		foreach (var ch in from.GetChildren())
		{
			if (ch is UnitPickerButt butt)
			{
				butt.GetParent().RemoveChild(butt);
				to.AddChild(butt);
				butt.Visible = condFunc(UnitManager.UnitTypeToId(butt.UnitType));
			}
		}
	}

	#endregion .Dev Specific
	#region .Serialization

	public JsonElement SerializeToElement()
	{
		return Serializer.SerializeToElement(new LevelSerializationData
		{
			Name = LevelName,
			AvailableUnits = m_AvailableUnits,
			RemoveableUnitGLs = [.. m_RemovableUnits.Select(u => u.GLocation)],
			UniManElem = Serializer.SerializeUnitManager(UniMan),
			WorldElem = Serializer.SerializeWorldPanel(World),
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

		m_AvailableUnits = data.AvailableUnits;
		SetLevelName(data.Name);
	}

	public bool SaveToDisk(string filePath)
	{
		var data = SerializeToElement();

		using var file = Godot.FileAccess.Open(filePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Save failed: couldn't open save file '{filePath}' for reading.");
			return false;
		}

		file.StoreString(Serializer.Serialize(data));
		return true;
	}

	public bool LoadFromDisk(string filePath)
	{
		World.Clear();
		Debug.PrintVerbose("Cleared the world");

		if (!Godot.FileAccess.FileExists(filePath))
		{
			Debug.PrintWarning($"Couldn't find save file: {filePath}");
			return false;
		}

		var fileContents = Godot.FileAccess.GetFileAsString(filePath);
		if (string.IsNullOrEmpty(fileContents))
		{
			Debug.PrintWarning($"Something happaned while loading file: {filePath}");
		}

		Deserialize(fileContents);
		return true;
	}

	#endregion // .Serialization
	#region .Godot Overrides

	public override void _UnhandledInput(InputEvent ev)
	{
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
		var path = Path;
		if (SaveToDisk(path))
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
			FileMode = FileDialog.FileModeEnum.SaveFile,
			Access = FileDialog.AccessEnum.Resources,
			Filters = ["*.json ; JSON save"],
			CurrentDir = PathManager.BuiltInLevelsFolderPath,
		};
		AddChild(dial);
		dial.FileSelected += path =>
		{
			if (!path.EndsWith(PathManager.LevelFileExtension))
			{
				path += PathManager.LevelFileExtension;
			}
			if (SaveToDisk(path))
			{
				Debug.PrintInfo("Saved");
			}
			else Debug.Assert(false, Godot.FileAccess.GetOpenError().ToString());

			LevelName = path.GetBaseName();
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
		Debug.Assert(IsDevInterfaceShown());
		SwitchToPlayInterface();
		SaveToDisk(Path);
	}

	private void OnBackToEdittingButt_Pressed()
	{
		Debug.Assert(!IsDevInterfaceShown());
		SwitchToDevInterface();
		LoadFromDisk(Path);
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

		SetState(new ESPlacingUnit(this, butt.UnitType));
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

	private void OnSimulationEnd()
	{
		Debug.Assert(m_CurrState is ISimulationState);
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
		// XLiEd.Text = newDims.X.ToString();
		// YLiEd.Text = newDims.Y.ToString();
	}

	#region .Inner Classes
	#region .States

	private abstract class EditorState(Editor parent)
	{
		protected readonly Editor m_Editor = parent;

		public abstract void SyncButtStates();
		public abstract void OnUnhandledInput(InputEvent ev);

		public virtual void OnProcess(double dt) { }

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
		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				var mev = (ev as InputEventMouse)!;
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
									SetState(new ESConnectorUEConnector(m_Editor, slid));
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
			else if (Input.IsActionPressed(InputManager.Names.EdDelete, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					m_Editor.UniMan.DeleteUnit(u);
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.EdUnitPick))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					var tu = u.GetType();
					foreach (var child in m_Editor.DevUnitPickerGrid.GetChildren())
					{
						if (child is UnitPickerButt butt && butt.UnitType == tu)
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

	private class ESPlacingUnit(Editor parent, Type tu) : EditorState(parent)
	{
		public Godot.Label CursorLabel => m_Editor.CursorLabel;
		public Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public UniPlacement Placement = new(parent, tu);

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				SetState(new ESIdle(m_Editor));
				Placement.Butt.ButtonPressed = false;
			}
			else if (Input.IsActionPressed(InputManager.Names.LeftClick, true))
			{
				var mousePos = m_Editor.GetLocalMousePosition();
				if (m_Editor.World.GetWorldRect().HasPoint(mousePos))
				{
					var info = Editor.GetUnitInfoForEditor(Placement.Butt.UnitType);
					Vector2I mgloc = m_Editor.World.GetMouseGridLocation();
					if (Unit.CanFitIn(m_Editor.World, mgloc, info.Dims, Placement.Dir))
					{
						Placement.Butt.Place(m_Editor.UniMan, mgloc, Placement.Dir);
					}
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.EdRotate, true))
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

	private class ESConnectorUEConnector : EditorState
	{
		public readonly Unit ConnectorUnit;
		public Godot.Label CursorLabel => m_Editor.CursorLabel;

		public ESConnectorUEConnector(Editor parent, Unit connectorUnit) : base(parent)
		{
			ConnectorUnit = connectorUnit;
			CursorLabel.Text = "Connecting...";
		}

		public override void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
		}

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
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
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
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
			Placement = new(parent, typeof(UNSlider)) { Prefix = "Out: " };
		}

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				var mgloc = m_Editor.World.GetMouseGridLocation();
				if (Unit.CanFitIn(m_Editor.World, mgloc, Vector2I.One, Direction.East))
				{
					var teleOut = m_Editor.UniMan.PlaceSlider(mgloc, Placement.Dir, 1);
					m_Editor.UniMan.AttachExtension(new UnitManager.UETeleporter(MatchingInput, teleOut, 2));
					SetState(new ESPlacingUnit(m_Editor, typeof(UNSlider)));
				}
				else
				{
					Debug.PrintVerbose("Nope, doesn't fit");
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				m_Editor.UniMan.DeleteUnit(MatchingInput);
				Debug.PrintVerbose("Cancelled");
				SetState(new ESPlacingUnit(m_Editor, typeof(UNSlider)));
			}
			if (Input.IsActionJustPressed(InputManager.Names.EdRotate, true))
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

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					var movedUnit = u;
					movedUnit.Deconstruct();
					Debug.PrintVerbose($"Picked up a {u.GetType().Name}");
					SetState(new ESPlacingMovedUnit(m_Editor, movedUnit));
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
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
			Placement = new(parent, movedUnit.GetType())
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

		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				Debug.PrintVerbose("Cancelled moving.");
				FloatingUnit.Construct(); // Where it originally was.
				// CursorLabel.Text = nameof(ESMoveTool);
				SetState(new ESMoveTool(m_Editor));
			}
			else if (Input.IsActionJustPressed(InputManager.Names.LeftClick, true))
			{
				var mousePos = m_Editor.GetLocalMousePosition();
				if (m_Editor.World.GetWorldRect().HasPoint(mousePos))
				{
					var mgloc = m_Editor.World.GetMouseGridLocation();
					if (Unit.CanFitIn(m_Editor.World, mgloc, FloatingUnit))
					{
						Debug.PrintVerbose($"Moved a {FloatingUnit.GetType().Name} from {FloatingUnit.GLocation} to {mgloc}");
						FloatingUnit.SetGLocation(mgloc);
						FloatingUnit.SetDirection(Placement.Dir);
						FloatingUnit.Construct();
						SetState(new ESMoveTool(m_Editor));
					}
					else
					{
						Debug.PrintVerbose("Nope, doesn't fit.");
					}
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.EdRotate, true))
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
		public override void OnUnhandledInput(InputEvent ev)
		{
			if (Input.IsActionJustPressed(InputManager.Names.EdRotationToolNorm, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					if (u.CanFaceDir(Direction.North) is false)
					{
						Debug.PrintVerbose($"Flipped a {u.GetType().Name}");
						u.Rotate180();
					}
					else
					{
						Debug.PrintVerbose($"Rotated a {u.GetType().Name} by 90 degrees");
						u.Rotate90();
					}

				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.EdRotationToolAlt, true))
			{
				if (m_Editor.UniMan.GetUnit(m_Editor.World.GetMouseGridLocation()) is { } u)
				{
					if (u.CanFaceDir(Direction.North) is false)
					{
						Debug.PrintVerbose($"Flipped a {u.GetType().Name}");
						u.Rotate180();
					}
					else
					{
						Debug.PrintVerbose($"Rotated a {u.GetType().Name} by -90 degrees");
						u.Rotate270();
					}
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick))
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
		public override void OnUnhandledInput(InputEvent ev) { }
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
		public override void OnUnhandledInput(InputEvent ev) { }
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

		public readonly Type UnitType;

		private readonly Editor m_Editor;
		private string m_Prefix;
		private string m_Postfix;
		private Direction m_Dir = Direction.East;

		public UniPlacement(Editor parentEditor, Type tu)
		{
			Debug.Assert(tu.IsAssignableTo(typeof(Unit)));
			m_Prefix = string.Empty;
			m_Postfix = string.Empty;
			m_Editor = parentEditor;
			UnitType = tu;

			CursorSprite.Texture = UnitManager.GetUnitTex(tu);

			UpdateCursorLabel();
			UpdateCursorSprite();
		}

		public void Rotate()
		{
			var info = Editor.GetUnitInfoForEditor(UnitType);
			Dir = info.CanFaceAllDirs ? Dir.Rotate90() : Dir is Direction.East ? Direction.West : Direction.East;
			UpdateCursorLabel();
			UpdateCursorSprite();
		}

		public readonly void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;

			var dims = Editor.GetUnitInfoForEditor(UnitType).Dims;
			var snappedMousePos = m_Editor.World.GetMouseSnappedPosition();
			CursorSprite.Position = snappedMousePos + 0.5f * m_Editor.World.CellWidth * (Vector2)dims;
			var mgloc = m_Editor.World.GetMouseGridLocation();
			CursorSprite.SelfModulate = Unit.CanFitIn(m_Editor.World, mgloc, dims, Dir)
				? Colors.White * 0.7f
				: Colors.Red   * 0.7f;
		}

		private readonly void UpdateCursorLabel()
		{
			CursorLabel.Text = $"{Prefix}{m_Dir}{Postfix}";
		}

		private readonly void UpdateCursorSprite()
		{
			CursorSprite.Rotation = m_Dir switch
			{
				Direction.North => -0.5f * Mathf.Pi,
				Direction.East  => 0f,
				Direction.South => +0.5f * Mathf.Pi,
				Direction.West  => Mathf.Pi,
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
