using Godot;
using System;
using System.Reflection.Metadata;

namespace ArFactory;

public static class SceneManager
{
	private static SceneTree? ms_Tree;
	private static SceneTree Tree => ms_Tree ?? throw new InvalidProgramException("SceneManager.Init was not called");
	public static bool IsInitialized() => ms_Tree is not null;
	public static void Init(SceneTree tree) => ms_Tree = tree;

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

	public static void QuitGame()
	{
		Tree.Quit();
	}

	public static void MoveToMainMenu()
	{
		Tree.ChangeSceneToPacked(MainMenuScene);
	}

	public static void MoveToEditorSelectMenu()
	{
		Tree.ChangeSceneToPacked(EditorSelectMenuScene);
	}

	public static void MoveToPlaySelectMenu()
	{
		Tree.ChangeSceneToPacked(PlaySelectMenuScene);
	}

	public static void MoveToEditingNewInternalLevel(string lvName)
	{
		var editor = LevelEditor.Instantiate();
		ChangeSceneToNodeImmediately(editor);
		editor.SetupAfterReady(lvName, true);

		SaveManager.StatReg.Register(lvName);
		SaveManager.StatReg.SaveToDisk();
		SaveManager.SaveInternalLevelToDisk(editor, editor.LevelFilePath);
	}

	public static bool MoveToEditingExistingInternalLevel(string lvName)
	{
		if (TrySwitchingToEditor(lvName) is not { } editor)
		{
			return false;
		}

		if (editor.IsVerified() != SaveManager.StatReg.IsVerified(lvName))
		{
			// For levels added manually, we don't know wether the level is verified or not until we load the damn 
			// thing.
			// TODO: Check the level file size, and if it's small enough, just load the damn thing just to see whether
			//       the level is verified or not.
			SaveManager.StatReg.SetVerified(lvName, editor.IsVerified());
			_ = SaveManager.StatReg.SaveToDisk();
		}

		return true;
	}

	public static bool MoveToPlayingLevel(string lvName)
	{
		if (TrySwitchingToEditor(lvName) is not { } editor)
		{
			return false;
		}

		editor.SwitchToPlayInterface();

		if (SaveManager.DynReg.HasLevelProgress(lvName))
		{
			if (!SaveManager.LoadLevelProgressFromDisk(editor))
			{
				Debug.PrintError($"Failed to load progress for level {lvName}; starting fresh...");

				// Bring the level back to a valid state (default state)
				SaveManager.LoadInternalLevelFromDisk(editor);
				_ = SaveManager.SaveLevelProgressToDisk(editor);

				SaveManager.DynReg.SetPassed(lvName, false);
				_ = SaveManager.StatReg.SaveToDisk();
			}
		}
		else
		{
			SaveManager.DynReg.RegisterLevelProgress(lvName);
			_ = SaveManager.StatReg.SaveToDisk();
		}

		return true;
	}

	/// <summary>
	/// Returns <see langword="null"/> on failure, it fails when loading the level from disk fails, because in that
	/// case there's nothing to edit...
	/// </summary>
	private static LevelEditor? TrySwitchingToEditor(string lvName)
	{
		var editor = LevelEditor.Instantiate();
		Tree.Root.AddChild(editor);
		editor.SetupAfterReady(lvName, true);
		if (!SaveManager.LoadInternalLevelFromDisk(editor))
		{
			// As far as I can tell, this should be impossible now.
			Debug.PrintError($"Couldn't load level from disk, cancelling scene switch to editor");
			Tree.Root.RemoveChild(editor);
			editor.QueueFree();
			return null;
		}

		Tree.Root.RemoveChild(editor);
		ChangeSceneToNodeImmediately(editor);
		return editor;
	}

	public static void MoveToTestHandlerScene()
	{
		// No messages while testing please.
		Debug.Level = Debug.DebugLevel.None;
		Tree.ChangeSceneToFile(PathManager.TestHandlerScenePath);
	}

	#endregion // .Transitions
	#region .Other

	public static Godot.PackedScene GetUnitScene(UnitTypeId id) => UnitManager.GetUnitScene(id);

	#endregion .Other
	#region .Helpers

	private static void ChangeSceneToNodeImmediately(Godot.Node sceneNode)
	{
		if (Tree.CurrentScene is { } currScene)
		{
			currScene.GetParent()?.RemoveChild(currScene);
			currScene.QueueFree();
		}
		Tree.Root.AddChild(sceneNode);
		Tree.CurrentScene = sceneNode;
	}

	private static void ChangeSceneToPackedImmediately(Godot.PackedScene newScene)
	{
		ChangeSceneToNodeImmediately(newScene.Instantiate());
	}

	private static void ChangeSceneToFileImmediately(string filePath)
	{
		ChangeSceneToPackedImmediately(GD.Load<Godot.PackedScene>(filePath));
	}

	#endregion // .Helpers
}
