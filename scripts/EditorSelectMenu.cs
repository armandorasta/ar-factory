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
			if (ev is InputEventMouseButton mev && (mev.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0)
			{
				DialPanel.Hide();
			}
		};
	}

	#region .Signal Handlers
	
	private void OnBackButt_Pressed()
	{
		SceneManager.MoveToMainMenu(GetTree());
	}

	private void OnAddButt_Pressed()
	{
		DialPanel.Show();
		NewLevelDial.OnShowing();
	}

	private void OnLevelDeleted(EditorSelectMenuElem elem)
	{
		LvVBox.RemoveChild(elem);
	}

	private void OnNewLevelDial_Canceled()
	{
		DialPanel.Hide();
	}

	#endregion .Signal Handlers
	#region .Misc

	private void LoadFromDisk()
	{
		var dir = Godot.DirAccess.Open(PathManager.LevelsFolderPath);
		Debug.AssertNotNull(dir, Godot.DirAccess.GetOpenError().ToString());
		
		var levelFileNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var lvName in levelFileNames)
		{
			var lvElem = EditorSelectMenuElem.Instantiate();
			LvVBox.AddChild(lvElem);
			lvElem.SetupAfterReady(lvName, false);
			lvElem.LevelDeleted += OnLevelDeleted;
		}
	}

	#endregion .Misc
}