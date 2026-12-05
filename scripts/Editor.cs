using System;
using System.Collections.Generic;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArFactory.Serialization;
using ArTest;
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
	
	#endregion .Top Panel
	#region .Bottom Panel

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/ToolsHBox")] 
	public Godot.HBoxContainer ToolsHBox = null!;
	
	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox")] 
	public Godot.HBoxContainer PlayHBox = null!;
	
	[NodePath("HUDLayer/BotPanel/MarCon/HBox/ButtPanel/MarCon/ButtsHBox/PlayButt")]
	public Godot.Button PlayButt = null!;
	
	[NodePath("HUDLayer/BotPanel/MarCon/HBox/ButtPanel/MarCon/ButtsHBox/HaltButt")]
	public Godot.Button HaltButt = null!;
	
	[NodePath("HUDLayer/BotPanel/MarCon/HBox/ButtPanel/MarCon/ButtsHBox/DebugButt")]
	public Godot.Button DebugButt = null!;

	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox/TicksLabel")] 
	public Godot.Label TicksLabel = null!;
	
	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox/SpeedHSlider")] 
	public Godot.HSlider SpeedSlider = null!;
	
	[NodePath("HUDLayer/BotPanel/MarCon/HBox/FactoryPan/MarCon/PlayHBox/TickSpeedLabel")] 
	public Godot.Label TickSpeedLabel = null!;
	
	#endregion .Bottom Panel
	
	[NodePath("HUDLayer/UnitPlacerMarCon")] 
	public Godot.MarginContainer UnitPlacerMarCon = null!;
	
	[NodePath("HUDLayer/UnitPlacerMarCon/Pan/MarCon/GCon")] 
	public Godot.GridContainer UnitPlacerGCon = null!;
	
	#endregion .Nodes
	#region .Non-Node Children
	
	public readonly Godot.Label CursorLabel = new ();
	public readonly Godot.Sprite2D CursorSprite = new();
	public readonly Godot.ButtonGroup UnitPickerButtGroup = new() { AllowUnpress = true };
	public readonly Godot.ButtonGroup ToolboxButtGroup = new() { AllowUnpress = true };
	
	#endregion .Non-Node Children

	public static Editor Instantiate() => SceneManager.EditorScene.Instantiate<Editor>();

	#region .Non-Static Fields
	
	// Publics
	public string LevelName { get; private set; } = "";
	public float DefaultTickMillis = 300.0f;
	public Simulator Simy = null!;
	public UnitManager UniMan => m_UniMan!;

	
	// Privates
	private EditorState m_CurrState;
	private UnitManager? m_UniMan;
	private readonly Dictionary<string, UnitPickerButtInfo> m_UnitPickerButtInfos = [];

	// Dev specific
	private List<Unit> m_RemovableUnits = [];
	private List<UnitTypeId> m_AvailableUnits = [];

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
		m_CurrState = new ESIdle(this);
	}

	public void SetupAfterReady(string lvName)
	{
		LevelName = lvName;
	}

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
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
		// TODO: Remove this after refactoring
		UnitPickerButtGroup.Pressed += OnUnitPicker_Pressed;
		
		AddUnitToPicker<UNSupplier>("Supplier", (l, d) => UniMan.PlaceSupplier(l, d, 1, [1, 2, 3, 4, 5, 6]));
		AddUnitToPicker<UNSlider>("Slider", (l, d) => UniMan.PlaceSlider(l, d, 1));
		AddUnitToPicker<UNBin>("Bin", (l, d) => UniMan.PlaceBin(l));
		AddUnitToPicker<UNBranch>("Branch", (l, d) => UniMan.PlaceBranch(l, d, 2, CmdIf.CheckType.Greater, 0));
		AddUnitToPicker<UNUpdater>("Updater", (l, d) => UniMan.PlaceUpdater(l, d, 2, UNUpdater.UpdateType.Double));
		AddUnitToPicker<UNDemander>("Demander", (l, d) => UniMan.PlaceDemander(l, d, [2, 4, 6, 8, 10, 12]));
		AddUnitToPicker<UNCombiner>("Combiner", (l, d) => UniMan.PlaceCombiner(l, d, 2, BinaryOperation.Add));
		AddUnitToPicker<UNCloner>("Cloner", (l, d) => UniMan.PlaceCloner(l, d, 2));
		
		AddUnitToPicker<UNSlider>("Teleporter", (l, d) =>
		{
			var teleIn = UniMan.PlaceSlider(l, d);
			SetState(new ESPlacingMatchingTeleOutput(this, teleIn));
			return teleIn;
		});
	}

	private void AddUnitToPicker<TUnit>(string text, Func<Vector2I, Direction, Unit> placementFunc)
		where TUnit : Unit
	{
		var editInfo = GetUnitInfoForEditor<TUnit>();
		var butt = new Godot.Button
		{
			Text = text,
			CustomMinimumSize = new Vector2I(0, 90),
			ButtonGroup = UnitPickerButtGroup,
			ToggleMode = true,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			Icon = UnitManager.GetUnitTex<TUnit>(),
			IconAlignment = HorizontalAlignment.Center,
			VerticalIconAlignment = VerticalAlignment.Top,
			ExpandIcon = true,
		};
		butt.AddThemeFontSizeOverride("font_size", 10);
		UnitPlacerGCon.AddChild(butt);
		m_UnitPickerButtInfos.Add(butt.Name, new()
		{
			TypeInfo = typeof(TUnit),
		});
	}

	private void InitCursorStuff()
	{
		CursorSprite.ApplyScale(Simy.World.CellWidth / 128.0f * Vector2.One);
		CursorSprite.SelfModulate = Colors.White * 0.7f;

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
	#region .Public Interface

	public void SetLevelName(string newName)
	{
		LevelName = newName;
	}

	#endregion .Public Interface
	#region .Dev Specific
	
	public void MarkUnitAsRemoveable(Unit unit)
	{
		throw new NotImplementedException();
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
			GD.Print($"Save failed: couldn't open save file '{filePath}' for reading.");
			return false;
		}

		file.StoreString(Serializer.Serialize(data));
		return true;
	}
	
	public bool LoadFromDisk(string filePath)
	{
		World.Clear();
		GD.Print("Cleared the world");

		if (!Godot.FileAccess.FileExists(filePath))
		{
			GD.PrintErr($"Couldn't find save file: {filePath}");
			return false;
		}

		var fileContents = Godot.FileAccess.GetFileAsString(filePath);
		if (string.IsNullOrEmpty(fileContents))
		{
			GD.PrintErr($"Something happaned while loading file: {filePath}");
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
		var path = PathManager.BuiltInLevelNameToPath(LevelName);
		if (SaveToDisk(path))
		{
			GD.Print($"Auto saved to '{path}'");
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
				GD.Print("Saved");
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
		var butt = (baseButt as Godot.Button)!;
		if (ToolboxButtGroup.GetPressedButton() is { } b)
		{
			b.ButtonPressed = false;	
		}

		SetState(new ESPlacingUnit(this, m_UnitPickerButtInfos[butt.Name].TypeInfo));
	}

	private void OnToolbox_Pressed(Godot.BaseButton baseButt)
	{
		if (UnitPickerButtGroup.GetPressedButton() is { } b)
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
			m_Editor.UnitPlacerMarCon.Hide();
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
									GD.Print("Connecting...");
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
					foreach (var info in m_Editor.m_UnitPickerButtInfos)
					{
						var tu = u.GetType();
						if (info.Value.TypeInfo == tu)
						{
							foreach (var butt in m_Editor.UnitPickerButtGroup.GetButtons())
							{
								if (butt.Name == info.Key)
								{
									butt.ButtonPressed = true;
									break;
								}
							}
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
			m_Editor.UnitPlacerMarCon.Show();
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
					var editInfo = m_Editor.m_UnitPickerButtInfos[Placement.Butt.Name];
					var info = Editor.GetUnitInfoForEditor(editInfo.TypeInfo);
					Vector2I mgloc = m_Editor.World.GetMouseGridLocation();
					if (Unit.CanFitIn(m_Editor.World, mgloc, info.Dims, Placement.Dir))
					{
						info.PlacementFunc.Invoke(m_Editor.UniMan, mgloc, Placement.Dir);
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
			m_Editor.UnitPlacerMarCon.Show();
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
						GD.Print("Hit the connecting slider bruh...");
					}
					else
					{
						var connSlid = (ConnectorUnit as UNSlider)!;
						m_Editor.UniMan.DetachExtensionFrom(connSlid);
						m_Editor.UniMan.AttachExtension(new UnitManager.UEConnector(connSlid, tgtSlid));
						GD.Print($"Connected slider on {connSlid!.GLocation} to the one on {tgtSlid.GLocation}");
						SetState(new ESIdle(m_Editor));
					}
				}
				else
				{
					GD.Print("Hit nothing and cancelled anyway");
					SetState(new ESIdle(m_Editor));
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				GD.Print("Lock cancelled");
				SetState(new ESIdle(m_Editor));
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerMarCon.Show();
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
			Placement = new(parent, typeof(UNTeleOutput)) { Prefix = "Out: " };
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
					SetState(new ESPlacingUnit(m_Editor, typeof(UNTeleOutput)));
				}
				else
				{
					GD.Print("Nope, doesn't fit");
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				m_Editor.UniMan.DeleteUnit(MatchingInput);
				GD.Print("Cancelled");
				SetState(new ESPlacingUnit(m_Editor, typeof(UNTeleInput)));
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
			m_Editor.UnitPlacerMarCon.Show();
			CursorLabel.Show();
		}

		public override void OnProcess(double dt)
		{
			CursorLabel.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
			CursorSprite.Position = m_Editor.GetLocalMousePosition() + Vector2.One * 50;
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
					GD.Print($"Picked up a {u.GetType().Name}");
					SetState(new ESPlacingMovedUnit(m_Editor, movedUnit));
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick, true))
			{
				GD.Print("Cancelled move tool");
				SetState(new ESIdle(m_Editor));
				m_Editor.ToolboxButtGroup.GetPressedButton().ButtonPressed = false;
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerMarCon.Show();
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
				GD.Print("Cancelled moving.");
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
						GD.Print($"Moved a {FloatingUnit.GetType().Name} from {FloatingUnit.GLocation} to {mgloc}");
						FloatingUnit.SetGLocation(mgloc);
						FloatingUnit.SetDirection(Placement.Dir);
						FloatingUnit.Construct();
						SetState(new ESMoveTool(m_Editor));
					}
					else
					{
						GD.Print("Nope, doesn't fit.");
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
			m_Editor.UnitPlacerMarCon.Show();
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
						GD.Print($"Flipped a {u.GetType().Name}");
						u.Rotate180();
					}
					else
					{
						GD.Print($"Rotated a {u.GetType().Name} by 90 degrees");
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
						GD.Print($"Flipped a {u.GetType().Name}");
						u.Rotate180();
					}
					else
					{
						GD.Print($"Rotated a {u.GetType().Name} by -90 degrees");
						u.Rotate270();
					}
				}
			}
			else if (Input.IsActionJustPressed(InputManager.Names.RightClick))
			{
				GD.Print("Cancelled rotation tool");
				SetState(new ESIdle(m_Editor));
				m_Editor.ToolboxButtGroup.GetPressedButton().ButtonPressed = false;
			}
		}

		public override void SyncButtStates()
		{
			HideEverythingForButtSync();
			m_Editor.ToolsHBox.Show();
			m_Editor.UnitPlacerMarCon.Show();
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
		public readonly Godot.ButtonGroup ButtGroup => m_Editor.UnitPickerButtGroup;
		public readonly Godot.Label CursorLabel => m_Editor.CursorLabel;
		public readonly Godot.Sprite2D CursorSprite => m_Editor.CursorSprite;
		public readonly Godot.Button Butt => (ButtGroup.GetPressedButton() as Button)!;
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
				Direction.East => 0f,
				Direction.South => +0.5f * Mathf.Pi,
				Direction.West => Mathf.Pi,
				_ => throw new NotImplementedException(),
			};
		}
	}

	private class UnitPickerButtInfo
	{
		public required Type TypeInfo;
	}

	private class UnitInfoForEditor
	{
		public Vector2I Dims = Vector2I.One;
		public bool CanFaceAllDirs = false;
		public required Func<UnitManager, Vector2I, Direction, Unit> PlacementFunc;
	}

	#endregion // .Other
	#endregion // .Inner Classes
}
