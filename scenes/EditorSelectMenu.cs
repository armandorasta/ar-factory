using Godot;
using System;
using System.IO;
using System.Linq;
using System.Linq.Expressions;

namespace ArFactory;

public partial class EditorSelectMenu : Godot.Control
{
	#region .Nodes

	[NodePath("%BackButt")]
	public Godot.Button BackButt = null!;

	[NodePath("%AddButt")]
	public Godot.Button AddButt = null!;

	[NodePath("%LvVBox")]
	public Godot.VBoxContainer LvVBox = null!;

	[NodePath("%DialPanel")]
	public Godot.Panel DialPanel = null!;

	[NodePath("%NewLevelFileDialog")]
	public NewLevelFileDialog NewLevelDial = null!;

	#endregion .Nodes


	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		LoadFromDisk();

		BackButt.Pressed += OnBackButt_Pressed;
		AddButt.Pressed += OnAddButt_Pressed;

		NewLevelDial.Canceled += OnNewLevelDial_Canceled;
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

	private void OnAddButt_Pressed()
	{
		DialPanel.Show();
		NewLevelDial.OnShowing();
	}

	private void OnLevel_Deleted(EditorSelectMenuElem elem)
	{
		LvVBox.RemoveChild(elem);

		_ = SaveManager.DeleteLevelFile(elem.LevId);
		SaveManager.StatReg.Unregister(elem.LevId);
		_ = SaveManager.StatReg.SaveToDisk();

		if (SaveManager.DynReg.HasLevelProgressId(elem.LevId))
		{
			for (var si = 0; si < DynamicRegistry.SlotCount; ++si)
			{
				if (SaveManager.DynReg.IsSlotPopulated(elem.LevId, si))
				{
					_ = SaveManager.DeleteLevelProgressFile(elem.LevId, si);
				}
			}
			SaveManager.DynReg.UnregisterLevelSolution(elem.LevId);
			_ = SaveManager.DynReg.SaveToDisk();
		}
	}

	private void OnNewLevelDial_Canceled()
	{
		DialPanel.Hide();
	}

	#endregion .Signal Handlers
	#region .Misc

	private void LoadFromDisk()
	{
		foreach (var lv in SaveManager.StatReg.GetEditHeadersIter())
		{
			var lvElem = EditorSelectMenuElem.Instantiate();
			LvVBox.AddChild(lvElem);
			lvElem.SetupAfterReady(lv.LevId, lv.IsVerified);
			lvElem.LevelDeleted += OnLevel_Deleted;
		}
	}

	#endregion .Misc
}