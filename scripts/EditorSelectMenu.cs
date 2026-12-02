using Godot;
using System;
using System.IO;
using System.Linq;

namespace ArFactory;

public partial class EditorSelectMenu : Godot.Control
{
	#region .Nodes
	[NodePath("Panel/VBoxContainer/TopMarCon/HBox/BackButt")]
	public Godot.Button BackButt = null!;
	[NodePath("Panel/VBoxContainer/TopMarCon/HBox/AddButt")]
	public Godot.Button AddButt = null!;
	[NodePath("Panel/VBoxContainer/LvMarCon/GridCon")]
	public Godot.GridContainer LevelGrid = null!;
	[NodePath("NewLevelFileDialog")]
	public NewLevelFileDialog NewLevelDial = null!;
	#endregion .Nodes

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		LoadFromDisk();

		BackButt.Pressed += OnBackButt_Pressed;
		AddButt.Pressed += OnAddButt_Pressed;
	}

	#region .Signal Handlers
	
	private void OnBackButt_Pressed()
	{
		SceneManager.MoveToMainMenu(GetTree());
	}

	private void OnAddButt_Pressed()
	{
		NewLevelDial.Show();
	}

	private void OnLevelDeleted(EditorSelectMenuElem elem)
	{
		LevelGrid.RemoveChild(elem);
	}

	#endregion .Signal Handlers
	#region .Misc

	private void LoadFromDisk()
	{
		var dir = Godot.DirAccess.Open(PathManager.LevelsFolderPath);
		Debug.AssertNotNull(dir);
		
		var levelFileNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var lvName in levelFileNames)
		{
			var lvElem = SceneManager.EditorSelectMenuElemScene.Instantiate<EditorSelectMenuElem>();
			LevelGrid.AddChild(lvElem);
			lvElem.SetupAfterReady(lvName, false);
			lvElem.LevelDeleted += OnLevelDeleted;
		}
	}

	#endregion .Misc
}