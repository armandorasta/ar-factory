using System;
using System.Linq;
using Godot;

namespace ArFactory;

public partial class PlaySelectMenu : Godot.Control
{
	public static PlaySelectMenu Instantiate() =>
		SceneManager.PlaySelectMenuScene.Instantiate<PlaySelectMenu>();

	#region .Nodes
	[NodePath("%BackButt")] public Godot.Button BackButt = null!;
	[NodePath("%LvVBox")] public Godot.VBoxContainer LvVBox = null!;
	[NodePath("%DialPanel")] public Godot.Panel DialPanel = null!;
	[NodePath("%TabCon")] public Godot.TabContainer TabCon = null!;
	[NodePath("%SlotsGrid")] public Godot.GridContainer SlotsGrid = null!;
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
		InitSlots();
		RebuildElems();

		BackButt.Pressed += () => SceneManager.MoveToMainMenu();

		TabCon.CurrentTab = 0;
		TabCon.Hide();
	}

	private void InitDialPanel()
	{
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

	private void InitSlots()
	{
		for (var i = 0; i < DynamicRegistry.SlotCount; ++i)
		{
			AddSlot(SlotsGrid, i);
		}
	}

	private void AddSlot(Node parent, int i)
	{
		var slot = SoluSlot.Instantiate();
		slot.Added += OnSoluSlot_Added;
		slot.Selected += OnSoluSlot_Selected;
		slot.Deleted += OnSoluSlot_Deleted;
		parent.AddChild(slot);
		if (slot.IsNodeReady())
		{
			slot.SetupAfterReady(i);
		}
		else
		{
			slot.Ready += () => slot.SetupAfterReady(i);
		}
	}

	#region .Signal Handlers


	private void OnNewLevelDial_Canceled()
	{
		DialPanel.Hide();
	}

	private void Elem_Selected(LevelId lvid) => SelectLevel(lvid);

	private void OnSoluSlot_Added(SoluSlot slot)
	{
		Debug.Assert(SaveManager.DynReg.IsSlotPopulated(m_SelectedLevId, slot.Index) is false);
		SaveManager.DynReg.SetSlotPopulated(m_SelectedLevId, slot.Index, true);
		// We have to do that to get the solution on disk...
		slot.SelectLevel(m_SelectedLevId);
		SceneManager.MoveToPlayingLevel(m_SelectedLevId, slot.Index);
	}

	private void OnSoluSlot_Selected(SoluSlot slot)
	{
		Debug.Assert(SaveManager.DynReg.IsSlotPopulated(m_SelectedLevId, slot.Index));
		SceneManager.MoveToPlayingLevel(m_SelectedLevId, slot.Index);
	}

	private void OnSoluSlot_Deleted(SoluSlot slot)
	{
		SaveManager.DeleteSolutionFile(m_SelectedLevId, slot.Index);
		SaveManager.DynReg.SetSlotPassed(m_SelectedLevId, slot.Index, false);
		SaveManager.DynReg.SetSlotPopulated(m_SelectedLevId, slot.Index, false);
		SaveManager.DynReg.SaveToDisk();
		slot.SelectLevel(m_SelectedLevId);
	}

	#endregion .Signal Handlers
	#region .Misc

	private void CatchUpWithChanges()
	{
		RebuildElems();
		SelectLevel(m_SelectedLevId);
	}

	private void SelectLevel(LevelId newLvId, bool bForce = false)
	{
		if (!bForce && newLvId == m_SelectedLevId)
		{
			return;
		}

		m_SelectedLevId = newLvId;

		if (newLvId == LevelId.Invalid)
		{
			TabCon.Hide();
			return;
		}

		TabCon.Show();
		SyncSoluSlots(newLvId);
	}

	private void SyncSoluSlots(LevelId newLvId)
	{
		if (!SaveManager.DynReg.HasSolutionId(newLvId))
		{
			SaveManager.DynReg.RegisterSolution(newLvId);
			// Only switch back to the mails tab if the level is still fresh for the player.
			TabCon.CurrentTab = 0;
		}

		foreach (var ch in SlotsGrid.GetChildren())
		{
			if (ch is SoluSlot slot) { slot.SelectLevel(newLvId); }
		}
	}

	private void RebuildElems()
	{
		LvVBox.RemoveAllChildren();
		foreach (var lvid in SaveManager.StatReg.GetAllLevelIds())
		{
			if (ShouldShowLevelInMenu(lvid))
			{
				AddElem(LvVBox, lvid);
			}
		}
	}

	private static bool ShouldShowLevelInMenu(LevelId lvid)
	{
		return SaveManager.StatReg.IsVerified(lvid)
			&& SaveManager.StatReg.GetReqLevels(lvid)
				.All(lvid =>
					SaveManager.DynReg.HasSolutionId(lvid) &&
					SaveManager.DynReg.IsPassedOnceBefore(lvid)
				);
	}

	private void AddElem(Node parent, LevelId lvid)
	{
		var lvElem = PlaySelectMenuElem.Instantiate();
		lvElem.Selected += Elem_Selected;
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

	#endregion .Misc
}