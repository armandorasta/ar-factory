using Godot;
using System;
using System.Reflection.Metadata;

namespace ArFactory;

public static class SceneManager
{
	#region .Scenes

	public static readonly Godot.PackedScene EditorScene =
		GD.Load<Godot.PackedScene>(PathManager.EditorScenePath);
	public static readonly Godot.PackedScene MainMenuScene =
		GD.Load<Godot.PackedScene>(PathManager.MainMenuScenePath);
	public static readonly Godot.PackedScene EditorSelectMenuScene =
		GD.Load<Godot.PackedScene>(PathManager.EditorSelectMenuScenePath);
	public static readonly Godot.PackedScene EditorSelectMenuElemScene =
		GD.Load<Godot.PackedScene>(PathManager.EditorSelectMenuElemScenePath);
	public static readonly Godot.PackedScene PlaySelectMenuScene =
		GD.Load<Godot.PackedScene>(PathManager.PlaySelectMenuScenePath);
	public static readonly Godot.PackedScene PlaySelectMenuElemScene =
		GD.Load<Godot.PackedScene>(PathManager.PlaySelectMenuElemScenePath);
	public static readonly Godot.PackedScene ItemScene =
		GD.Load<Godot.PackedScene>("uid://b6xq57m5popir");
	public static readonly Godot.PackedScene UnitPickerButtScene =
		GD.Load<Godot.PackedScene>("uid://dl2fwj48pssj6");
	public static readonly Godot.PackedScene SelectionPanelScene =
		GD.Load<Godot.PackedScene>(PathManager.SelectionPanelScenePath);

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

	public static void MoveToPlaySelectMenu(Godot.SceneTree tree)
	{
		tree.ChangeSceneToPacked(PlaySelectMenuScene);
	}

	public static void MoveToEditingNewInternalLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = LevelEditor.Instantiate();
		ChangeSceneToNodeImmediately(tree, editor);
		editor.SetupAfterReady(lvName, true);

		SaveManager.RegisterInternalLevel(lvName);
		SaveManager.SaveStaticRegistryToDisk();
		SaveManager.SaveInternalLevelToDisk(editor, editor.LevelFilePath);
	}

	public static bool MoveToEditingExistingInternalLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = TrySwitchingToEditor(tree, lvName);
		if (editor is null) { return false; }

		if (editor.IsVerified() != SaveManager.IsInternalLevelVerified(lvName))
		{
			// For levels added manually, we don't know wether the level is verified or not until we load the damn 
			// thing.
			// TODO: Check the level file size, and if it's small enough, just load the damn thing just to see whether
			//       the level is verified or not.
			SaveManager.SetInternalLevelVerified(lvName, editor.IsVerified());
			SaveManager.SaveStaticRegistryToDisk();
		}

		return true;
	}

	public static bool MoveToPlayingLevel(Godot.SceneTree tree, string lvName)
	{
		var editor = TrySwitchingToEditor(tree, lvName);
		if (editor is null) { return false; }

		editor.SwitchToPlayInterface();

		if (SaveManager.IsLevelProgressRegistered(lvName))
		{
			if (!SaveManager.LoadLevelProgressFromDisk(editor))
			{
				Debug.PrintError($"Failed to load progress for level {lvName}; starting fresh...");

				// Bring the level back to a valid state (default state)
				SaveManager.LoadInternalLevelFromDisk(editor);
				_ = SaveManager.SaveLevelProgressToDisk(editor);

				SaveManager.SetLevelPassed(lvName, false);
				_ = SaveManager.SaveDynamicRegistryToDisk();
			}
		}
		else
		{
			SaveManager.RegisterLevelProgress(lvName);
			_ = SaveManager.SaveDynamicRegistryToDisk();
		}

		return true;
	}

	/// <summary>
	/// Returns <see langword="null"/> on failure, it fails when loading the level from disk fails, because in that
	/// case there's nothing to edit...
	/// </summary>
	private static LevelEditor? TrySwitchingToEditor(SceneTree tree, string lvName)
	{
		var editor = LevelEditor.Instantiate();
		tree.Root.AddChild(editor);
		editor.SetupAfterReady(lvName, true);
		if (!SaveManager.LoadInternalLevelFromDisk(editor))
		{
			// As far as I can tell, this should be impossible now.
			Debug.PrintError($"Couldn't load level from disk, cancelling scene switch to editor");
			tree.Root.RemoveChild(editor);
			editor.QueueFree();
			return null;
		}

		tree.Root.RemoveChild(editor);
		ChangeSceneToNodeImmediately(tree, editor);
		return editor;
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

	private static void ChangeSceneToFileImmediately(Godot.SceneTree tree, string filePath)
	{
		ChangeSceneToPackedImmediately(tree, GD.Load<Godot.PackedScene>(filePath));
	}

	#endregion // .Helpers
}
