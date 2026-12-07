using Godot;
using System;
using System.Reflection.Metadata;

namespace ArFactory;

public static class SceneManager
{
	#region .Scenes

	public static readonly Godot.PackedScene EditorScene = 
		GD.Load<Godot.PackedScene>(PathManager.EditorScenePath);
	public static readonly Godot.PackedScene EditorSelectMenuElemScene = 
		GD.Load<Godot.PackedScene>(PathManager.EditorSelectMenuElemScenePath);
	public static readonly Godot.PackedScene MainMenuScene = 
		GD.Load<Godot.PackedScene>(PathManager.MainMenuScenePath);
	public static readonly Godot.PackedScene EditorSelectMenuScene = 
		GD.Load<Godot.PackedScene>(PathManager.EditorSelectMenuScenePath);
	public static readonly Godot.PackedScene ItemScene = 
		GD.Load<Godot.PackedScene>("uid://b6xq57m5popir");
	public static readonly Godot.PackedScene UnitPickerButtScene = 
		GD.Load<Godot.PackedScene>("uid://dl2fwj48pssj6");
	
	#endregion .Scenes
	#region .Transitions

	public static void QuitGame(Godot.SceneTree tree)
	{
		tree.Quit();
	}
		
	public static void MoveToMainMenu(Godot.SceneTree tree)
	{
		tree.ChangeSceneToPacked(MainMenuScene);
	}

	public static void MoveToEditorSelectMenu(Godot.SceneTree tree)
	{
		tree.ChangeSceneToPacked(EditorSelectMenuScene);
	}

	public static void MoveToEditingNewLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = Editor.Instantiate();
		ChangeSceneToNodeImmediately(tree, editor);
		editor.SetupAfterReady(lvName, true);
		editor.SaveToDisk(PathManager.InternalLevelNameToPath(lvName));

		SaveManager.RegisterNewMainLevel(lvName);
		SaveManager.SaveToDisk();
	}

	public static void MoveToEditingExistingLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = Editor.Instantiate();
		ChangeSceneToNodeImmediately(tree, editor);
		editor.SetupAfterReady(lvName, true);
		editor.LoadFromDisk(PathManager.InternalLevelNameToPath(lvName));
		// editor.AddToAvailableUnits(UnitTypeId.Slider);
		// editor.AddToAvailableUnits(UnitTypeId.Updater);
	}

	public static void MoveToTestHandlerScene(Godot.SceneTree tree)
	{
		// No messages while testing please.
		Debug.Level = Debug.DebugLevel.None;
		tree.ChangeSceneToFile(PathManager.TestHandlerScenePath);
	}

	#endregion // .Transitions
	#region .Other
	
	public static Godot.PackedScene GetUnitScene(UnitTypeId id) => UnitManager.GetUnitScene(id);

	#endregion .Other
	#region .Helpers
		
	private static void ChangeSceneToNodeImmediately(Godot.SceneTree tree, Godot.Node sceneNode)
	{
		if (tree.CurrentScene is { } currScene)
		{
			currScene.GetParent()?.RemoveChild(currScene);
			currScene.QueueFree();
		}
		tree.Root.AddChild(sceneNode);
		tree.CurrentScene = sceneNode;
	}

	private static void ChangeSceneToPackedImmediately(Godot.SceneTree tree, Godot.PackedScene newScene)
	{
		ChangeSceneToNodeImmediately(tree, newScene.Instantiate());
	}

	#endregion // .Helpers
}
