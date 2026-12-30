using System;
using Godot;

namespace ArFactory;

public partial class PlaySelectMenu : Godot.Control
{
	public static PlaySelectMenu Instantiate() =>
		SceneManager.PlaySelectMenuScene.Instantiate<PlaySelectMenu>();

	#region .Nodes

	[NodePath("%BackButt")]
	public Godot.Button BackButt = null!;

	[NodePath("VBox/HBox/LvPanel/ScrollCon/LvVBox")]
	public Godot.VBoxContainer LvVBox = null!;

	[NodePath("%DialPanel")]
	public Godot.Panel DialPanel = null!;

	[NodePath("%TabCon")]
	public Godot.TabContainer TabCon = null!;

	[NodePath("%SlotsGrid")]
	public Godot.GridContainer SlotsGrid = null!;

	#endregion .Nodes

	private LevelId m_SelectedLevId = LevelId.Invalid;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		LoadFromDisk();

		BackButt.Pressed += () => SceneManager.MoveToMainMenu();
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

		TabCon.Hide();
		for (var i = 0; i < DynamicRegistry.SlotCount; ++i)
		{
			var slot = SoluSlot.Instantiate();
			SlotsGrid.AddChild(slot);
			slot.SetupAfterReady(i);
			slot.Added += OnSoluSlot_Added;
			slot.Selected += OnSoluSlot_Selected;
			slot.Deleted += OnSoluSlot_Deleted;
		}
	}

	#region .Signal Handlers

	private void OnNewLevelDial_Canceled()
	{
		DialPanel.Hide();
	}

	private void Elem_Selected(LevelId lvid)
	{
		TabCon.Show();
		m_SelectedLevId = lvid;

		if (!SaveManager.DynReg.HasSolutionId(lvid))
		{
			// Only switch back to the mails tab if the level is still fresh for the player.
			TabCon.CurrentTab = 0;
			SaveManager.DynReg.RegisterSolution(lvid);
		}

		foreach (var ch in SlotsGrid.GetChildren())
		{
			if (ch is SoluSlot slot)
			{
				slot.SelectLevel(lvid);
			}
		}
	}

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
		SaveManager.DeleteLevelProgressFile(m_SelectedLevId, slot.Index);
		SaveManager.DynReg.SetSlotPassed(m_SelectedLevId, slot.Index, false);
		SaveManager.DynReg.SetSlotPopulated(m_SelectedLevId, slot.Index, false);
		SaveManager.DynReg.SaveToDisk();
		slot.SelectLevel(m_SelectedLevId);
	}

	#endregion .Signal Handlers
	#region .Misc

	private void LoadFromDisk()
	{
		foreach (var lvid in SaveManager.StatReg.GetAllLevelIds())
		{
			if (SaveManager.StatReg.IsVerified(lvid))
			{
				var lvElem = PlaySelectMenuElem.Instantiate();
				LvVBox.AddChild(lvElem);
				lvElem.Selected += Elem_Selected;
				// var bPassed = SaveManager.DynReg.HasLevelProgressId(lv.lvid) && SaveManager.DynReg.IsPassed(lv.lvid);
				var bPassed = false;
				lvElem.SetupAfterReady(lvid, bPassed);
			}
		}
	}

	#endregion .Misc
}