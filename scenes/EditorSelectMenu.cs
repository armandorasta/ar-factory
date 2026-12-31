using Godot;
using System;
using System.IO;
using System.Linq;
using System.Linq.Expressions;

namespace ArFactory;

public partial class EditorSelectMenu : Godot.Control
{
	public static EditorSelectMenu Instantiate() =>
		SceneManager.EditorSelectMenuScene.Instantiate<EditorSelectMenu>();

	#region .Nodes

	[NodePath("%BackButt")] public Godot.Button BackButt = null!;
	[NodePath("%AddButt")] public Godot.Button AddButt = null!;
	[NodePath("%LvVBox")] public Godot.VBoxContainer LvVBox = null!;
	[NodePath("%DialPanel")] public Godot.Panel DialPanel = null!;
	[NodePath("%NewLevelFileDialog")] public NewLevelFileDialog NewLevelDial = null!;
	[NodePath("%AddReqLevelDialog")] public AddReqLevelDialog AddReqLevelDial = null!;
	[NodePath("%TabCon")] public Godot.TabContainer TabCon = null!;
	[NodePath("%ReqVBox")] public Godot.VBoxContainer ReqVBox = null!;
	[NodePath("%AddReqButt")] public Godot.Button AddReqButt = null!;

	#endregion .Nodes


	private LevelId m_SelectedLevId = LevelId.Invalid;

	public override void _EnterTree()
	{
		if (IsNodeReady())
		{
			CatchUpWithChanges();
		}
	}

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		InitElems();
		InitDialPanel();

		BackButt.Pressed += OnBackButt_Pressed;
		AddButt.Pressed += OnAddButt_Pressed;
		AddReqButt.Pressed += OnAddReqButt_Pressed;
		TabCon.CurrentTab = 0;
		TabCon.Hide();
	}

	private void InitDialPanel()
	{
		NewLevelDial.Accepted += OnNewLevelDial_Accepted;
		NewLevelDial.Canceled += OnNewLevelDial_Canceled;
		AddReqLevelDial.Selected += AddReqLevelDial_Selected;
		DialPanel.Hide();
		DialPanel.MouseFilter = MouseFilterEnum.Stop;
		DialPanel.GuiInput += ev =>
		{
			const Godot.MouseButtonMask lrFlag = Godot.MouseButtonMask.Left | Godot.MouseButtonMask.Right;
			if (ev is InputEventMouseButton mev && (mev.ButtonMask & lrFlag) != 0)
			{
				DialPanel.Hide();
			}
		};
	}

	private void InitElems()
	{
		foreach (var lvid in SaveManager.StatReg.GetAllLevelIds())
		{
			AddLevelElem(lvid);
		}
	}

	private void AddLevelElem(LevelId lvid)
	{
		var lvElem = EditorSelectMenuElem.Instantiate();
		lvElem.Selected += OnLevel_Selected;
		lvElem.Deleted += OnLevel_Deleted;
		LvVBox.AddChild(lvElem);
		lvElem.SetupAfterReady(lvid);
	}

	#region .Signal Handlers

	private void OnBackButt_Pressed()
	{
		SceneManager.MoveToMainMenu();
	}

	private void OnAddButt_Pressed()
	{
		DialPanel.Show();
		NewLevelDial.Show();
		AddReqLevelDial.Hide();
		NewLevelDial.OnShowing();
	}

	private void OnAddReqButt_Pressed()
	{
		DialPanel.Show();
		NewLevelDial.Hide();
		AddReqLevelDial.Show();
		AddReqLevelDial.OnShowing(m_SelectedLevId);
	}

	private void OnLevel_Selected(EditorSelectMenuElem elem)
	{
		/// Because of this, we are actually syncing requested levels twice: Once here, once when this
		/// scene enters the tree again. I could fix it by just setting <see cref="m_SelectedLevId"/> 
		/// directly and that's it but meh...
		/// The double sync only happens when we enter the level tho.
		SelectLevel(elem.LevId);
	}

	private void OnLevel_Deleted(EditorSelectMenuElem elem)
	{
		LvVBox.RemoveChild(elem);

		_ = SaveManager.DeleteLevelFile(elem.LevId);
		SaveManager.StatReg.Unregister(elem.LevId);
		_ = SaveManager.StatReg.SaveToDisk();

		if (SaveManager.DynReg.HasSolutionId(elem.LevId))
		{
			for (var si = 0; si < DynamicRegistry.SlotCount; ++si)
			{
				if (SaveManager.DynReg.IsSlotPopulated(elem.LevId, si))
				{
					_ = SaveManager.DeleteLevelProgressFile(elem.LevId, si);
				}
			}
			SaveManager.DynReg.UnregisterSolution(elem.LevId);
			_ = SaveManager.DynReg.SaveToDisk();
		}
	}

	private void OnNewLevelDial_Accepted(string lvName)
	{
		var lvid = SaveManager.StatReg.RegisterNew(lvName);
		DialPanel.Hide();
		AddLevelElem(lvid);
		DialPanel.Hide();
		SceneManager.MoveToEditingNewInternalLevel(lvName, lvid);
	}

	private void OnNewLevelDial_Canceled()
	{
		DialPanel.Hide();
	}

	private void AddReqLevelDial_Selected(LevelId lvid)
	{
		Debug.Assert(!SaveManager.StatReg.IsReqLevel(m_SelectedLevId, lvid));
		SaveManager.StatReg.AddReqLevel(m_SelectedLevId, lvid);
		SaveManager.StatReg.SaveToDisk();
		SyncReqLevels();
		DialPanel.Hide();
	}

	private void OnReqLevel_Deleted(LevelId lvid)
	{
		Debug.Assert(SaveManager.StatReg.IsReqLevel(m_SelectedLevId, lvid));
		SaveManager.StatReg.RemoveReqLevel(m_SelectedLevId, lvid);
		SaveManager.StatReg.SaveToDisk();
		SyncReqLevels();
	}

	#endregion .Signal Handlers
	#region .Misc

	private void CatchUpWithChanges()
	{
		SyncWithRegistry();
		SyncReqLevels();
	}

	private void SelectLevel(LevelId newLvId, bool bForce = false)
	{
		if (!bForce && newLvId == m_SelectedLevId)
		{
			return;
		}

		if (newLvId == LevelId.Invalid)
		{
			TabCon.Hide();
			return;
		}

		TabCon.Show();

		m_SelectedLevId = newLvId;
		SyncReqLevels();
	}

	private void SyncReqLevels()
	{
		foreach (var ch in ReqVBox.GetChildren())
		{
			ReqVBox.RemoveChild(ch);
			ch.QueueFree();
		}

		if (m_SelectedLevId != LevelId.Invalid)
		{
			foreach (var lvid in SaveManager.StatReg.GetReqLevels(m_SelectedLevId))
			{
				var rq = ReqLevel.Instantiate();
				rq.Deleted += OnReqLevel_Deleted;
				ReqVBox.AddChild(rq);
				rq.SetupAfterReady(lvid);
			}
		}
	}

	private void SyncWithRegistry()
	{
		Debug.Assert(LvVBox.GetChildCount() > 0);
		foreach (var ch in LvVBox.GetChildren())
		{
			if (ch is EditorSelectMenuElem elem) { elem.SyncWithRegistry(); }
		}
	}

	#endregion .Misc
}