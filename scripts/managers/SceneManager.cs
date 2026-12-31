using Godot;
using System;
using System.Reflection.Metadata;

namespace ArFactory;

public static class SceneManager
{
	#region .Scenes

	public static readonly Godot.PackedScene EditorScene = LoadScene(PathManager.EditorScenePath);
	public static readonly Godot.PackedScene MainMenuScene = LoadScene(PathManager.MainMenuScenePath);

	public static readonly Godot.PackedScene EditorSelectMenuScene = LoadScene(PathManager.EditorSelectMenuScenePath);
	public static readonly Godot.PackedScene EditorSelectMenuElemScene = LoadScene(PathManager.EditorSelectMenuElemScenePath);
	public static readonly Godot.PackedScene ReqLevelScene = LoadScene(PathManager.ReqLevelScenePath);
	public static readonly Godot.PackedScene AddReqLevelDialogElemScene = LoadScene(PathManager.AddReqLevelDialogElemScenePath);

	public static readonly Godot.PackedScene PlaySelectMenuScene = LoadScene(PathManager.PlaySelectMenuScenePath);
	public static readonly Godot.PackedScene PlaySelectMenuElemScene = LoadScene(PathManager.PlaySelectMenuElemScenePath);
	public static readonly Godot.PackedScene SoluSlotScene = LoadScene(PathManager.SoluSlotScenePath);

	public static readonly Godot.PackedScene ItemScene = LoadScene(PathManager.ItemScenePath);
	public static readonly Godot.PackedScene UnitPickerButtScene = LoadScene(PathManager.UnitPickerButtScenePath);
	public static readonly Godot.PackedScene SelectionPanelScene = LoadScene(PathManager.SelectionPanelScenePath);

	#endregion .Scenes
	#region .State

	private static SceneTree? ms_Tree;
#if DEBUG
	private static SceneTree Tree => ms_Tree ?? throw new InvalidProgramException("SceneManager.Init was not called");
#else
	private static SceneTree Tree => ms_Tree!;
#endif
	public static bool IsInitialized() => ms_Tree is not null;
	public static void Init(SceneTree tree) => ms_Tree = tree;


	private static EditorSelectMenu EditorSelectMenuNode =>
		m_EditorSelectMenuNode ??= EditorSelectMenu.Instantiate();
	private static PlaySelectMenu PlaySelectMenuNode =>
		m_PlaySelectMenuNode ??= PlaySelectMenu.Instantiate();


	private static EditorSelectMenu? m_EditorSelectMenuNode;
	private static PlaySelectMenu? m_PlaySelectMenuNode;

	#endregion .State
	#region .Transitions

	public static void QuitGame()
	{
		Tree.Quit();
	}

	public static void MoveToMainMenu()
	{
		var currScene = Tree.CurrentScene;
		if (currScene is EditorSelectMenu or PlaySelectMenu)
		{
			ChangeSceneToPackedNoFree(MainMenuScene);
		}
		else
		{
			ChangeSceneToPackedImmediately(MainMenuScene);
		}
	}

	public static void MoveToEditorSelectMenu()
	{
		Tree.ChangeSceneToNode(EditorSelectMenuNode);
	}

	public static void MoveToPlaySelectMenu()
	{
		Tree.ChangeSceneToNode(PlaySelectMenuNode);
	}

	public static void MoveToEditingNewInternalLevel(string lvName, LevelId lvid)
	{
		Debug.Assert(Tree.CurrentScene is EditorSelectMenu);

		var editor = LevelEditor.Instantiate();
		ChangeSceneToNodeNoFree(editor);
		editor.SetupAfterReady(lvid, true);

		SaveManager.StatReg.SaveToDisk();
		SaveManager.SaveInternalLevelToDisk(editor, editor.LevelFilePath);
	}

	public static bool MoveToEditingExistingInternalLevel(LevelId lvid)
	{
		Debug.Assert(Tree.CurrentScene is EditorSelectMenu);
		if (TrySwitchingToEditor(lvid) is not { } editor)
		{
			return false;
		}

		if (editor.IsVerified() != SaveManager.StatReg.IsVerified(lvid))
		{
			// For levels added manually, we don't know wether the level is verified or not until we load the damn 
			// thing.
			// TODO: Check the level file size, and if it's small enough, just load the damn thing just to see whether
			//       the level is verified or not.
			SaveManager.StatReg.SetVerified(lvid, editor.IsVerified());
			_ = SaveManager.StatReg.SaveToDisk();
		}

		return true;
	}

	public static bool MoveToPlayingLevel(LevelId lvid, int slotIndex)
	{
		Debug.Assert(Tree.CurrentScene is PlaySelectMenu);
		if (TrySwitchingToEditor(lvid) is not { } editor)
		{
			return false;
		}

		editor.SetSlotIndex(slotIndex);
		// Side-effect from having the `verification` and `passing` flags be the same but different 
		// depending on context.
		editor.SetVerified(false);
		editor.SwitchToPlayInterface();

		if (!SaveManager.DynReg.IsSlotPopulated(lvid, slotIndex))
		{
			SaveManager.DynReg.SetSlotPopulated(lvid, slotIndex, true);
			_ = editor.SaveProgress();
		}
		else if (!SaveManager.LoadLevelProgressFromDisk(editor))
		{
			Debug.PrintError(
				$"Failed to load progress for level {SaveManager.FmtLvName(lvid, editor.LevelName, slotIndex)};"
				+ " starting fresh...");

			// Bring the level back to a valid state (default state)
			SaveManager.LoadInternalLevelFromDisk(editor);
			editor.SetVerified(false); // Verified not passed.
			_ = editor.SaveProgress();
		}

		return true;
	}

	private static Godot.PackedScene LoadScene(string scenePath) => GD.Load<Godot.PackedScene>(scenePath);

	/// <summary>
	/// Returns <see langword="null"/> on failure, it fails when loading the level from disk fails, because in that
	/// case there's nothing to edit...
	/// </summary>
	private static LevelEditor? TrySwitchingToEditor(LevelId lvid)
	{
		var editor = LevelEditor.Instantiate();
		Tree.Root.AddChild(editor);
		editor.SetupAfterReady(lvid, true);
		if (!SaveManager.LoadInternalLevelFromDisk(editor))
		{
			// As far as I can tell, this should be impossible now.
			Debug.PrintError($"Couldn't load level from disk, cancelling scene switch to editor");
			Tree.Root.RemoveChild(editor);
			editor.QueueFree();
			return null;
		}

		Tree.Root.RemoveChild(editor);
		ChangeSceneToNodeNoFree(editor);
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
		Debug.Assert(sceneNode.GetParent() is null);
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

	/// <summary>
	/// Changes immediately to the next scene, but does not free the old scene and returns it.
	/// </summary>
	/// <param name="sceneNode"></param>
	/// <returns></returns>
	private static Node? ChangeSceneToNodeNoFree(Godot.Node sceneNode)
	{
		Debug.Assert(sceneNode.GetParent() is null);
		var currScene = Tree.CurrentScene;
		currScene.GetParent()?.RemoveChild(currScene);
		Tree.Root.AddChild(sceneNode);
		Tree.CurrentScene = sceneNode;
		return currScene;
	}

	private static void ChangeSceneToPackedNoFree(Godot.PackedScene newScene)
	{
		ChangeSceneToNodeNoFree(newScene.Instantiate());
	}

	#endregion // .Helpers
}
