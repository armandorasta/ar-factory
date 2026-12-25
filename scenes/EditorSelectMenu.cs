using Godot;
using System;
using System.IO;
using System.Linq;

namespace ArFactory;

public partial class EditorSelectMenu : Godot.Control
{
	#region .Nodes

	[NodePath("VBox/TopPanel/TopMarCon/HBox/BackButt")]
	public Godot.Button BackButt = null!;

	[NodePath("VBox/TopPanel/TopMarCon/HBox/AddButt")]
	public Godot.Button AddButt = null!;

	[NodePath("VBox/HBox/LvPanel/ScrollCon/LvVBox")]
	public Godot.VBoxContainer LvVBox = null!;

	[NodePath("DialPanel")]
	public Godot.Panel DialPanel = null!;

	[NodePath("DialPanel/CenCon/NewLevelFileDialog")]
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
		var lvName = elem.LevelName;
		LvVBox.RemoveChild(elem);
		var lvPath = PathManager.InternalLevelNameToPath(lvName);
		Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(lvPath));

		SaveManager.StatReg.Delete(lvName);
		SaveManager.StatReg.SaveToDisk();

		// This way if we add a level with the same name, it doesn't magically get this progress.
		if (SaveManager.DynReg.HasLevelProgress(lvName))
		{
			SaveManager.DynReg.DeleteLevelProgress(lvName);
			SaveManager.DynReg.SaveToDisk();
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
			lvElem.SetupAfterReady(lv.Name, lv.IsVerified);
			lvElem.LevelDeleted += OnLevel_Deleted;
		}
	}

	#endregion .Misc
}