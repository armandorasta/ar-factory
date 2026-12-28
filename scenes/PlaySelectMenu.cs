using System;
using Godot;

namespace ArFactory;

public partial class PlaySelectMenu : Godot.Control
{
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
			slot.Selected += OnSoluSlot_Selected;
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
		TabCon.CurrentTab = 0;
		m_SelectedLevId = lvid;

		if (!SaveManager.DynReg.HasLevelProgressId(lvid))
		{
			SaveManager.DynReg.RegisterLevelSolution(lvid);
		}

		foreach (var ch in SlotsGrid.GetChildren())
		{
			if (ch is SoluSlot slot)
			{
				slot.SelectLevel(lvid);
			}
		}
	}

	private void OnSoluSlot_Selected(int slotIndex)
	{
		SceneManager.MoveToPlayingLevel(m_SelectedLevId, slotIndex);
	}

	#endregion .Signal Handlers
	#region .Misc

	private void LoadFromDisk()
	{
		foreach (var lv in SaveManager.StatReg.GetEditHeadersIter())
		{
			if (lv.IsVerified)
			{
				var lvElem = PlaySelectMenuElem.Instantiate();
				LvVBox.AddChild(lvElem);
				lvElem.Selected += Elem_Selected;
				// var bPassed = SaveManager.DynReg.HasLevelProgressId(lv.lvid) && SaveManager.DynReg.IsPassed(lv.lvid);
				var bPassed = false;
				lvElem.SetupAfterReady(lv.LevId, bPassed);
			}
		}
	}

	#endregion .Misc
}