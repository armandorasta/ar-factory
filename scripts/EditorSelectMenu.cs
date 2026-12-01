using Godot;
using System;
using System.IO;
using System.Linq;

namespace ArFactory;

public partial class EditorSelectMenu : Godot.Control
{
	#region .Nodes
	public Godot.Button BackButt = null!;
	public Godot.Button AddButt = null!;
	public Godot.GridContainer LevelGrid = null!;
	#endregion .Nodes

	public override void _Ready()
	{
		BackButt = GetNode<Godot.Button>("Panel/VBoxContainer/TopMarCon/HBox/BackButt");
		AddButt = GetNode<Godot.Button>("Panel/VBoxContainer/TopMarCon/HBox/AddButt");
		LevelGrid = GetNode<Godot.GridContainer>("Panel/VBoxContainer/LvMarCon/GridCon");

		LoadFromDisk();
	}

	#region .Signal Handlers
	
	private void OnBackButt_Pressed()
	{
		SceneManager.MoveToMainMenu(GetTree());
	}

	private void OnAddButt_Pressed()
	{
		SceneManager.MoveToEditingNewLevel(GetTree());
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
			lvElem.SetLevelName(lvName);
		}
	}

	#endregion .Misc
}