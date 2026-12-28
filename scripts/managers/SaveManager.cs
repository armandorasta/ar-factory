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
	/// </summary>
	public static bool SaveLevelProgressToDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(DynReg.HasLevelProgressId(editor.LevId));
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
		Debug.Assert(DynReg.HasLevelProgressId(editor.LevId));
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
	/// This is a brute-force search in the disk, it doesn't check the <see cref="StaticRegistry"/> at all.
	/// Returns <see langword="false"/> if deleting the level file fails.
	/// If the level does not exist in the first place, it returns <see langword="true"/> anyway and does nothing.
	/// </summary>
	public static bool DeleteLevelFile(LevelId lvid)
	{
		using var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		foreach (var fileName in dir.GetFiles())
		{
			if (PathManager.TryParseLevelFileName(fileName, out var currlvid, out var currLvName))
			{
				if (currlvid == lvid)
				{
					Debug.Assert(currLvName == StatReg.GetName(lvid));
					Debug.PrintInfo($"Deleting level {currLvName} with id {currlvid}...");
					var path = $"{PathManager.InternalLevelsFolderPath}/{fileName}";
					if (Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(path)) is not Error.Ok)
					{
						Debug.PrintError("Failed to move level to trash");
						return false;
					}

					return true; // Bombed successfully.
				}
			}
		}

		return true; // Not found.
	}

	/// <summary> 
	/// This is a brute-force search in the disk, it doesn't check the <see cref="DynamicRegistry"/> at all.
	/// It does nothing when there's no progress and returns <see langword="true"/> in that case.
	/// </summary>
	public static bool DeleteLevelProgressFile(LevelId lvid, int slotIndex)
	{
		using var dir = Godot.DirAccess.Open(PathManager.LevelProgressFolderPath);
		foreach (var fileName in dir.GetFiles())
		{
			if (PathManager.TryParseLevelProgressFileName(fileName,
				out var diskLvId, out var diskLvName, out var diskSlotIndex))
			{
				if (diskLvId == lvid)
				{
					Debug.Assert(diskLvName == SaveManager.StatReg.GetName(diskLvId));
					Debug.PrintVerbose($"Deleting progress for {FmtLvName(diskLvId, diskLvName, diskSlotIndex)}...");
					var path = $"{PathManager.LevelProgressFolderPath}/{fileName}";
					if (Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(path)) is not Error.Ok)
					{
						Debug.PrintError("Failed to move level progress to trash");
						return false;
					}

					return true; // Bombed successfully.
				}
			}
		}

		return true; // Not found.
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

	public static string FmtLvName(LevelId lvid, string lvName, int slotIndex = -1)
	{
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

/// < summary> 
/// Contains info about all solution slots, essentially a collection of <see cref="LevelProgressSerializationData"/>.
/// </summary>
// public record LevelSolutionSerializationData
// {
// 	/// <summary>
// 	/// Used to match with valid saves, depends on the content of the level.
// 	/// </summary>
// 	[JsonInclude] public required string Hash;
// 	[JsonInclude] public required LevelId LevId;
// 	[JsonInclude] public required List<LevelProgressSerializationData> Slots;
// }
