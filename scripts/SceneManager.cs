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

	private static readonly Godot.PackedScene ms_MainMenuScene = 
		GD.Load<Godot.PackedScene>(PathManager.MainMenuScenePath);
	private static readonly Godot.PackedScene ms_EditorSelectMenuScene = 
		GD.Load<Godot.PackedScene>(PathManager.EditorSelectMenuScenePath);
	
	#endregion .Scenes
	#region .Transitions
		
	public static void MoveToMainMenu(Godot.SceneTree tree)
	{
		tree.ChangeSceneToPacked(ms_MainMenuScene);
	}

	public static void MoveToEditorSelectMenu(Godot.SceneTree tree)
	{
		tree.ChangeSceneToPacked(ms_EditorSelectMenuScene);
	}

	public static void MoveToEditingNewLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = EditorScene.Instantiate<Editor>();
		ChangeSceneToNodeImmediately(tree, editor);
		editor.SetupAfterReady(lvName);
		editor.Serialize(PathManager.LevelNameToPath(lvName));
	}


	public static void MoveToEditingExistingLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = EditorScene.Instantiate<Editor>();
		ChangeSceneToNodeImmediately(tree, editor);
		editor.SetupAfterReady(lvName);
		editor.Deserialize(PathManager.LevelNameToPath(lvName));
	}

	public static void MoveToTestHandlerScene(Godot.SceneTree tree)
	{
		tree.ChangeSceneToFile(PathManager.TestHandlerScenePath);
	}

	#endregion // .Transitions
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
