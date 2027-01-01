using ArFactory.Serialization;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Intrinsics.X86;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

public static class SaveManager
{
	public static readonly int CurrentVersion = 1;
	public static readonly string DefaultHash = "0000000000000000";

	public static readonly StaticRegistry StatReg = new();
	public static readonly DynamicRegistry DynReg = new();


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

	/// <summary>
	/// Must be called after <see cref="LoadInternalLevelFromDisk"/>.
	/// Returns <see langword="false"/> when saving fails.
	/// Crashes if no such solution exists.
	/// </summary>
	public static bool SaveSolutionToDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(DynReg.HasSolutionId(editor.LevId));
		filePath ??= editor.SolutionFilePath;
		var gloPath = ProjectSettings.GlobalizePath(filePath);
		Debug.PrintInfo($"Saving solution to: '{gloPath}'...");

		if (!MakeSureFolderExists(PathManager.LevelSolutionFolderPath))
		{
			return false;
		}

		using var file = Godot.FileAccess.Open(filePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Saving solution failed, couldn't open save file for reading.");
			return false;
		}

		if (!file.StoreString(editor.SerializeSolution()))
		{
			Debug.PrintError($"StoreString failed with error:\n{file.GetError()}");
			return false;
		}

		return true;
	}

	public static bool LoadSolutionFromDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(DynReg.HasSolutionId(editor.LevId));
		filePath ??= editor.SolutionFilePath;
		Debug.PrintInfo($"Loading solution from: '{filePath}'...");
		if (!Godot.FileAccess.FileExists(filePath))
		{
			Debug.PrintWarning($"Couldn't find solution save file...");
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

		try { editor.DeserializeSolution(fileContents); }
		catch (JsonException ex)
		{
			Debug.PrintError($"Could not deserialize solution with error:\n{ex.Message}");
			return false;
		}
		return true;
	}

	/// <summary>
	/// Only deletes the file and does not write to <see cref="StaticRegistry"/>.
	/// Returns <see langword="true"/> when the file was deleted successfully.
	/// Returns <see langword="false"/> when deleting the file fails.
	/// Crashes when the file does not actually exist.
	/// </summary>
	public static bool DeleteLevelFile(LevelId lvid)
	{
		var lvName = StatReg.GetName(lvid);
		var path = PathManager.GenerateLevelPath(lvid, lvName);
		if (!Godot.FileAccess.FileExists(path))
		{
			throw new InvalidOperationException(
				$"Tried to delete non-existant file for level {FmtLvName(lvid, lvName)}");
		}

		Debug.PrintVerbose($"Deleting level {FmtLvName(lvid, lvName)}...");
		if (Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(path)) is not Error.Ok)
		{
			Debug.PrintError("Failed to move level file to trash");
			return false;
		}

		return true;
	}

	/// <summary> 
	/// Only deletes the file and does not write to <see cref="DynamicRegistry"/>.
	/// Returns <see langword="true"/> when the file was deleted successfully.
	/// Returns <see langword="false"/> when deleting the file fails.
	/// Crashes when the file does not actually exist.
	/// </summary>
	public static bool DeleteSolutionFile(LevelId lvid, int slotIndex)
	{
		var lvName = StatReg.GetName(lvid);
		var path = PathManager.GenerateSolutionPath(lvid, lvName, slotIndex);
		if (!Godot.FileAccess.FileExists(path))
		{
			throw new InvalidOperationException(
				$"Tried to delete non-existant solution for {FmtLvName(lvid, lvName, slotIndex)}");
		}

		Debug.PrintVerbose($"Deleting solution for {FmtLvName(lvid, lvName, slotIndex)}...");
		if (Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(path)) is not Error.Ok)
		{
			Debug.PrintError("Failed to move solution to trash");
			return false;
		}

		return true;
	}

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

	public static string FmtLvName(LevelId lvid, string? lvName = null, int slotIndex = -1)
	{
		lvName ??= StatReg.GetName(lvid);
		var slotStr = "";
		if (slotIndex >= 0)
		{
			slotStr = $", slot: {slotIndex}";
		}
		return $"'{lvName}' (id: {lvid}{slotStr})";
	}


	#endregion .General Helpers
}

public record struct UnitRestrictionSerializationInfo(Vector2I GL, LevelEditor.UnitRestriction Restr);

/// <summary>
/// This contains the things the dev has added and nothing by the user, a fresh copy of the level you might call it.
/// Used by the game whenever you want to start your solution all over.
/// </summary>
public record LevelSerializationData
{
	/// <summary>
	/// Used to match with valid saves, depends on the content of the level.
	/// </summary>
	[JsonInclude] public required string Hash;
	/// <summary>
	/// Version of the game itself.
	/// </summary>
	[JsonInclude] public required int Version;
	/// <summary>
	/// Name of the level.
	/// </summary>
	[JsonInclude] public required string Name;
	[JsonInclude] public required LevelId LevId;
	[JsonInclude] public required bool IsVerified;
	/// <summary>
	/// Units player can use in the solution.
	/// </summary>
	[JsonInclude] public required List<UnitTypeId> AvailableUnits = [];
	[JsonInclude] public required JsonElement WorldElem;
	[JsonInclude] public required JsonElement UniManElem;
	/// <summary>
	/// Units with restrictions on deletion and moving...
	/// </summary>
	[JsonInclude] public required List<UnitRestrictionSerializationInfo> UnitRestrs = [];
}

/// < summary> 
/// This contains info related to the solution of the user in certain level.
/// This here won't be loaded by the dev editor... Well probably not.
/// </summary>
public record LevelProgressSerializationData
{
	/// <summary>
	/// Version of the game itself.
	/// </summary>
	[JsonInclude] public required int Version;
	[JsonInclude] public required int SlotIndex;
	/// <summary>
	/// Used to match with valid saves, depends on the content of the level.
	/// </summary>
	[JsonInclude] public required string Hash;
	[JsonInclude] public required bool IsPassed;
	[JsonInclude] public required LevelId LevId;
	[JsonInclude] public required JsonElement WorldElem;
	[JsonInclude] public required JsonElement UniManElem;
	/// <summary>
	/// Units with restrictions on deletion and moving...
	/// </summary>
	[JsonInclude] public required List<UnitRestrictionSerializationInfo> UnitRestrs = [];
}

public record struct EmailInfo(string Sender, bool IsRecieved, string Content);
