using ArFactory.Serialization;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

public static class SaveManager
{
	public static readonly int CurrentVersion = 1;
	public static readonly string DefaultHash = "0000000000000000";

	public static readonly StaticRegistry StatReg = new();
	public static readonly DynamicRegistry DynReg = new();


	public static bool SaveLevelProgressToDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(DynReg.HasLevelProgressId(editor.LevelId));
		filePath ??= editor.ProgressFilePath;
		var gloPath = ProjectSettings.GlobalizePath(filePath);
		Debug.PrintInfo($"Saving progress to: '{gloPath}'...");

		if (!MakeSureFolderExists(PathManager.LevelProgressFolderPath))
		{
			return false;
		}

		using var file = Godot.FileAccess.Open(filePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Saving progress failed, couldn't open save file for reading.");
			return false;
		}

		if (!file.StoreString(editor.SerializeProgress()))
		{
			Debug.PrintError($"StoreString failed with error:\n{file.GetError()}");
			return false;
		}

		return true;
	}

	public static bool LoadLevelProgressFromDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(DynReg.HasLevelProgressId(editor.LevelId));
		filePath ??= editor.ProgressFilePath;
		Debug.PrintInfo($"Loading progress from: '{filePath}'...");
		if (!Godot.FileAccess.FileExists(filePath))
		{
			Debug.PrintWarning($"Couldn't find progress save file...");
			return false;
		}

		var fileContents = Godot.FileAccess.GetFileAsString(filePath);
		if (string.IsNullOrEmpty(fileContents))
		{
			Debug.PrintWarning($"Something happaned while loading the file.");
			return false;
		}

		editor.World.Clear();
		Debug.PrintVerbose("Cleared the world");

		try { editor.DeserializeProgress(fileContents); }
		catch (JsonException ex)
		{
			Debug.PrintError($"Could not deserialize level progress with error:\n{ex.Message}");
			return false;
		}
		return true;
	}

	/// <summary>
	/// There are many things that can fail in this function, but it only returns <see langword="false"/> if deleting
	/// the file fails.
	/// </summary>
	public static bool DeleteLevel(int lvId, string lvName)
	{
		var lvPath = PathManager.GenerateLevelPath(lvId, lvName);
		var res = Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(lvPath));
		if (res is not Error.Ok)
		{
			return false;
		}

		StatReg.Delete(lvId);
		_ = StatReg.SaveToDisk();

		if (SaveManager.DynReg.HasLevelProgressId(lvId))
		{
			SaveManager.DynReg.DeleteLevelProgress(lvId);
			_ = SaveManager.DynReg.SaveToDisk();
		}

		return true;
	}

	#region .Internal Levels

	public static bool SaveInternalLevelToDisk(LevelEditor editor, string? filePath = null)
	{
		filePath ??= editor.LevelFilePath;
		Debug.PrintInfo($"Saving internal level to '{filePath}'...");
		using var file = Godot.FileAccess.Open(filePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Couldn't open save file with error:\n{Godot.FileAccess.GetOpenError()}.");
			return false;
		}

		if (!file.StoreString(editor.Serialize()))
		{
			Debug.PrintError($"StoreString failed with error:\n{file.GetError()}!");
			return false;
		}

		return true;
	}

	/// <summary>
	/// Editor must be inside the tree and fully initialized before you call this!<br/>
	/// </summary>
	public static bool LoadInternalLevelFromDisk(LevelEditor editor, string? filePath = null)
	{
		filePath ??= editor.LevelFilePath;

		Debug.PrintInfo($"Loading internal level from '{filePath}'...");
		if (!Godot.FileAccess.FileExists(filePath))
		{
			Debug.PrintError($"Couldn't find save file!");
			return false;
		}

		var fileContents = Godot.FileAccess.GetFileAsString(filePath);
		if (string.IsNullOrEmpty(fileContents))
		{
			Debug.PrintError($"Something happaned while loading file with error:\n{Godot.FileAccess.GetOpenError()}");
			return false;
		}

		editor.World.Clear();
		editor.RemoveAllAvailableUnits();
		Debug.PrintVerbose("Cleared: world, available and frozen units");

		try { editor.Deserialize(fileContents); }
		catch (JsonException ex)
		{
			Debug.PrintError($"Could not deserialize level '{filePath}' with error:\n{ex.Message}");
			return false;
		}

		return true;
	}

	#endregion .Internal Levels

	public static void LoadEverything()
	{
		if (!StatReg.IsLoaded())
		{
#if CAN_MODIFY_INTERNALS
			if (!StatReg.LoadFromDisk())
			{
				StatReg.StartFromZero();
			}

			if (StatReg.SyncWithDisk(out var bFoundNewLevels) && bFoundNewLevels)
			{
				StatReg.SaveToDisk();
			}
			else
			{
				// We don't care if it fails...
			}
#else // CAN_MODIFY_INTERNALS
			if (!StatReg.LoadFromDisk())
			{
				SceneManager.QuitGame();
				throw new CriticalException("Game internals were currupted");
			}
#endif // CAN_MODIFY_INTERNALS
		}

		if (!DynReg.IsLoaded())
		{
			if (!DynReg.LoadFromDisk())
			{
				DynReg.StartFromZero();
			}

			if (DynReg.SyncWithDisk(out var bFoundImportedProgress) && bFoundImportedProgress)
			{
				DynReg.SaveToDisk();
			}
			else
			{
				// We don't care if it fails...
			}
		}
	}

	#region .General Helpers

	/// <summary>
	/// If it was deleted by the user somehow, this creates it as Godot does not create folders implicitly when opening
	/// save files.
	/// This returns <see langword="false"/> when creating the folder fails.
	/// </summary>
	public static bool MakeSureFolderExists(string folderPath)
	{
		var absPath = ProjectSettings.GlobalizePath(folderPath);
		Debug.PrintInfo($"Making sure folder '{absPath}' exists...");

		if (!Godot.DirAccess.DirExistsAbsolute(absPath))
		{
			Debug.PrintWarning($"It does not exist, so creating it...");
			var res = Godot.DirAccess.MakeDirAbsolute(absPath);
			if (res is not Error.Ok)
			{
				Debug.PrintError($"Creating it failed!");
			}
			return res is Error.Ok;
		}
		else return true;
	}

	#endregion .General Helpers
}
