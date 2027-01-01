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
	[NodePath("%AddLevelButt")] public Godot.Button AddLevelButt = null!;
	[NodePath("%LvVBox")] public Godot.VBoxContainer LvVBox = null!;
	[NodePath("%DialPanel")] public Godot.Panel DialPanel = null!;
	[NodePath("%NewLevelFileDialog")] public NewLevelFileDialog NewLevelDial = null!;
	[NodePath("%AddReqLevelDialog")] public AddReqLevelDialog AddReqLevelDial = null!;
	[NodePath("%TabCon")] public Godot.TabContainer TabCon = null!;
	[NodePath("%ReqVBox")] public Godot.VBoxContainer ReqVBox = null!;
	[NodePath("%AddReqButt")] public Godot.Button AddReqButt = null!;
	[NodePath("%MailVBox")] public Godot.VBoxContainer MailVBox = null!;

	#endregion .Nodes


	private LevelId m_SelectedLevId = LevelId.Invalid;

	public override void _EnterTree()
	{
		if (IsNodeReady())
		{
			CallDeferred(nameof(CatchUpWithChanges));
		}
	}

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		InitDialPanel();
		RebuildElems();

		BackButt.Pressed += OnBackButt_Pressed;
		AddLevelButt.Pressed += OnAddLevelButt_Pressed;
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

	#region .Signal Handlers

	private void OnBackButt_Pressed()
	{
		SceneManager.MoveToMainMenu();
	}

	private void OnAddLevelButt_Pressed()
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

	private void OnLevel_Selected(LevelId lvid)
	{
		/// Because of this, we are actually syncing requested levels twice: Once here, once when this
		/// scene enters the tree again. I could fix it by just setting <see cref="m_SelectedLevId"/> 
		/// directly and that's it but meh...
		/// The double sync only happens when we enter the level tho.
		SelectLevel(lvid);
	}

	private void OnLevel_Deleted(LevelId lvid)
	{
		_ = SaveManager.DeleteLevelFile(lvid);
		SaveManager.StatReg.Unregister(lvid);
		_ = SaveManager.StatReg.SaveToDisk();

		if (SaveManager.DynReg.HasSolutionId(lvid))
		{
			for (var si = 0; si < DynamicRegistry.SlotCount; ++si)
			{
				if (SaveManager.DynReg.IsSlotPopulated(lvid, si))
				{
					_ = SaveManager.DeleteSolutionFile(lvid, si);
				}
			}
			SaveManager.DynReg.UnregisterSolution(lvid);
			_ = SaveManager.DynReg.SaveToDisk();
		}

		RebuildElems();
	}

	private void OnNewLevelDial_Accepted(string lvName)
	{
		var lvid = SaveManager.StatReg.RegisterNew(lvName);
		RebuildElems();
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
		RebuildReqLevels();
		DialPanel.Hide();
	}

	private void OnReqLevel_Deleted(LevelId lvid)
	{
		Debug.Assert(SaveManager.StatReg.IsReqLevel(m_SelectedLevId, lvid));
		SaveManager.StatReg.RemoveReqLevel(m_SelectedLevId, lvid);
		SaveManager.StatReg.SaveToDisk();
		RebuildReqLevels();
	}

	#endregion .Signal Handlers
	#region .Misc

	private void CatchUpWithChanges()
	{
		RebuildElems();
		RebuildReqLevels();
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
		RebuildReqLevels();
	}

	private void RebuildReqLevels()
	{
		ReqVBox.RemoveAllChildren();
		if (m_SelectedLevId != LevelId.Invalid)
		{
			foreach (var lvid in SaveManager.StatReg.GetReqLevels(m_SelectedLevId))
			{
				AddReqLevel(ReqVBox, lvid);
			}
		}
	}

	private void RebuildElems()
	{
		LvVBox.RemoveAllChildren();
		foreach (var lvid in SaveManager.StatReg.GetAllLevelIds())
		{
			AddLevelElem(LvVBox, lvid);
		}
	}

	private void AddLevelElem(Node parent, LevelId lvid)
	{
		var lvElem = EditorSelectMenuElem.Instantiate();
		lvElem.Selected += OnLevel_Selected;
		lvElem.Deleted += OnLevel_Deleted;
		parent.AddChild(lvElem);
		if (lvElem.IsNodeReady())
		{
			lvElem.SetupAfterReady(lvid);
		}
		else
		{
			lvElem.Ready += () => lvElem.SetupAfterReady(lvid);
		}
	}

	private void AddReqLevel(Node parent, LevelId lvid)
	{
		var rq = ReqLevel.Instantiate();
		rq.Deleted += OnReqLevel_Deleted;
		parent.AddChild(rq);
		if (rq.IsNodeReady())
		{
			rq.SetupAfterReady(lvid);
		}
		else
		{
			rq.Ready += () => rq.SetupAfterReady(lvid);
		}
	}

	private void AddEMail(Node parent)
	{

	}

	#endregion .Misc
}