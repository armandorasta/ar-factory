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

	private static Dictionary<string, EditHeader> ms_InternalEditHeaders = null!;
	private static Dictionary<string, PlayHeader> ms_PlayHeaders = null!;

	#region .Level Header

	public static bool IsInternalLevel(string lvName)
	{
		return ms_InternalEditHeaders.ContainsKey(lvName);
	}

	public static bool IsInternalLevelVerified(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		return ms_InternalEditHeaders[lvName].IsVerified;
	}

	public static string GetInternalLevelHash(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		return ms_InternalEditHeaders[lvName].Hash;
	}

	public static void RegisterInternalLevel(string lvName)
	{
		Debug.Assert(!IsInternalLevel(lvName));
		Debug.PrintVerbose($"Registering new level '{lvName}'");
		WriteInternalEditHeader(lvName, DefaultHash, false);
	}

	public static void DeleteInternalLevel(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		Debug.PrintVerbose($"Deleting level '{lvName}'");
		DeleteInternalEditHeader(lvName);
	}

	public static void SetInternalLevelVerified(string lvName, bool bVerified)
	{
		Debug.Assert(IsInternalLevel(lvName));
		WriteInternalEditHeader(lvName, GetInternalLevelHash(lvName), bVerified);
	}

	public static void SetInternalLevelHash(string lvName, string hash)
	{
		Debug.Assert(IsInternalLevel(lvName));
		WriteInternalEditHeader(lvName, hash, IsInternalLevelVerified(lvName));
	}

	public static IEnumerable<EditHeader> GetInternalLevelEditHeadersIter()
	{
		return ms_InternalEditHeaders.Values;
	}

	/// <summary>
	/// Adds a new element, or overrides the old one.
	/// </summary>
	private static void WriteInternalEditHeader(string lvName, string hash, bool bVerified)
	{
		Debug.Assert(hash.Length is 16);
		ms_InternalEditHeaders[lvName] = new EditHeader { Name = lvName, Hash = hash, IsVerified = bVerified };
	}

	/// <summary>
	/// Adds a new element, or does nothing if the element was already there.
	/// </summary>
	private static bool TryWriteInternalEditHeader(string lvName, string hash, bool bVerified)
	{
		return ms_InternalEditHeaders.TryAdd(lvName, new() { Name = lvName, Hash = hash, IsVerified = bVerified });
	}

	private static void DeleteInternalEditHeader(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		ms_InternalEditHeaders.Remove(lvName);
	}

	#endregion .Level Header
	#region .Level Progress

	public static bool IsLevelProgressRegistered(string lvName)
	{
		return ms_PlayHeaders.ContainsKey(lvName);
	}

	public static void RegisterLevelProgress(string lvName)
	{
		Debug.Assert(!IsLevelProgressRegistered(lvName));
		WritePlayHeader(lvName, false);
	}

	public static void DeleteLevelProgress(string lvName)
		=> DeletePlayHeader(lvName);

	public static void SetLevelPassed(string lvName, bool bPassed)
	{
		Debug.Assert(IsLevelProgressRegistered(lvName));
		WritePlayHeader(lvName, bPassed);
	}

	public static bool SaveLevelProgressToDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(IsLevelProgressRegistered(editor.LevelName));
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

		SetLevelPassed(editor.LevelName, editor.IsVerified());
		return true;
	}

	public static bool LoadLevelProgressFromDisk(LevelEditor editor, string? filePath = null)
	{
		Debug.Assert(IsLevelProgressRegistered(editor.LevelName));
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

	private static void WritePlayHeader(string lvName, bool bVerified)
	{
		ms_PlayHeaders[lvName] = new PlayHeader { Name = lvName, IsPassed = bVerified };
	}

	private static bool TryWritePlayHeader(string lvName, bool bVerified)
	{
		return ms_PlayHeaders.TryAdd(lvName, new() { Name = lvName, IsPassed = bVerified });
	}

	private static void DeletePlayHeader(string lvName)
	{
		Debug.Assert(IsLevelProgressRegistered(lvName));
		ms_PlayHeaders.Remove(lvName);
	}

	#endregion .Level Progress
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
	#region .Registries

	public static void LoadEverything()
	{
		if (!IsStaticRegistryLoaded())
		{
#if CAN_MODIFY_INTERNALS
			if (!LoadStaticRegistryFromDisk())
			{
				StartStaticRegistryFromScratch();
			}

			if (CheckAndAddManuallyAddedInternalLevels(out var bFoundNewLevels) && bFoundNewLevels)
			{
				SaveStaticRegistryToDisk();
			}
			else
			{
				// We don't care if it fails...
			}
#else // CAN_MODIFY_INTERNALS
			if (!LoadStaticRegistryFromDisk())
			{
				SceneManager.QuitGame(GetTree());
				throw new CriticalException("Game internals were currupted");
			}
#endif // CAN_MODIFY_INTERNALS
		}

		if (!IsDynamicRegistryLoaded())
		{
			if (!LoadDynamicRegistryFromDisk())
			{
				StartDynamicRegistryFromScratch();
			}

			if (CheckAndAddManuallyAddedLevelProgress(out var bFoundImportedProgress) && bFoundImportedProgress)
			{
				SaveDynamicRegistryToDisk();
			}
			else
			{
				// We don't care if it fails...
			}
		}
	}

	/// <summary>
	/// This function only works when I am in the editor, as things become read-only with the shipped game.
	/// </summary>
	public static bool SaveStaticRegistryToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.StaticSaveFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open static save at: {PathManager.StaticSaveFilePath}");
			return false;
		}
		return file.StoreString(Serializer.Serialize(SerializeStaticRegistryToElement()));
	}

	/// <summary>
	/// Dynamic registry contains level progress, and generally all the stuff that can change while playing the game
	/// after it's shipped.
	/// </summary>
	public static bool SaveDynamicRegistryToDisk()
	{
		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicSaveFilePath);
		Debug.PrintInfo($"Saving dynamic save to: '{gloPath}'...");

		if (!MakeSureFolderExists(PathManager.ExternalSaveFolderPath))
		{
			return false;
		}

		using var file = Godot.FileAccess.Open(PathManager.DynamicSaveFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open dynamic save file.");
			return false;
		}
		return file.StoreString(Serializer.Serialize(SerializeDynamicRegistryToElement()));
	}

	public static bool IsStaticRegistryLoaded() => ms_InternalEditHeaders is not null;
	public static bool IsDynamicRegistryLoaded() => ms_PlayHeaders is not null;

	/// <summary>
	/// The function must not fail in production.
	/// </summary>
	public static bool LoadStaticRegistryFromDisk()
	{
		Debug.Assert(!IsStaticRegistryLoaded());
		var filePath = PathManager.StaticSaveFilePath;
		if (!Godot.FileAccess.FileExists(PathManager.StaticSaveFilePath))
		{
			Debug.PrintWarning($"Tried to load static save file at '{filePath}', but there wasn't any; starting fresh");
			return false;
		}
		else
		{
			Debug.PrintInfo($"Loading static save file '{filePath}'...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.StaticSaveFilePath);
			Debug.Assert(fileContents is not null, Godot.FileAccess.GetOpenError().ToString());
			try { DeserializeStaticRegistry(fileContents); }
			catch (JsonException ex)
			{
				Debug.PrintError($"Could not deserialize static registry with error:\n{ex.Message}");
				return false;
			}
		}

		Debug.PrintVerbose($"Internal level registry has a total of {ms_InternalEditHeaders!.Count} levels");
		return true;
	}

	public static bool LoadDynamicRegistryFromDisk()
	{
		Debug.Assert(!IsDynamicRegistryLoaded());

		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicSaveFilePath);
		if (!Godot.FileAccess.FileExists(PathManager.DynamicSaveFilePath))
		{
			Debug.PrintWarning($"Tried to load dynamic save file '{gloPath}', but there wasn't any; starting fresh");
			return false;
		}
		else
		{
			Debug.PrintInfo($"Loading dynamic save file '{gloPath}'...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.DynamicSaveFilePath);
			Debug.Assert(fileContents is not null, Godot.FileAccess.GetOpenError().ToString());
			try { DeserializeDynamicRegistry(fileContents); }
			catch (JsonException ex)
			{
				Debug.PrintError($"Could not dynamic registry '{gloPath}' with error:\n{ex.Message}");
				return false;
			}
		}

		Debug.PrintVerbose($"Dynamic registry has progress for a total of {ms_PlayHeaders!.Count} levels");
		return true;
	}

#if CAN_MODIFY_INTERNALS
	private static void StartStaticRegistryFromScratch()
	{
		ms_InternalEditHeaders = [];
	}
#endif

	private static void StartDynamicRegistryFromScratch()
	{
		ms_PlayHeaders = [];
	}

#if CAN_MODIFY_INTERNALS
	/// <summary>
	/// Returns <see langword="false"/> when the folder for internal levels is not there, and creating it failed as well.
	/// </summary>
	private static bool CheckAndAddManuallyAddedInternalLevels(out bool bRegistryModified)
	{
		Debug.Assert(IsStaticRegistryLoaded());

		if (!MakeSureFolderExists(PathManager.InternalLevelsFolderPath))
		{
			bRegistryModified = true;
			return false;
		}

		bRegistryModified = false;
		using var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		var diskLvNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var diskLvName in diskLvNames)
		{
			if (!ms_InternalEditHeaders.ContainsKey(diskLvName))
			{
				WriteInternalEditHeader(diskLvName, DefaultHash, false);
				Debug.PrintWarning($"Level '{diskLvName}' was added manually it seems");
				bRegistryModified = true;
			}
		}
		foreach (var regLvName in ms_InternalEditHeaders.Keys.ToArray())
		{
			if (!diskLvNames.Contains(regLvName))
			{
				Debug.PrintWarning($"Level '{regLvName}' was deleted manually it seems");
				DeleteInternalEditHeader(regLvName);
				bRegistryModified = true;
			}
		}

		if (bRegistryModified)
		{
			Debug.PrintVerbose($"Now static registry has progress for a total of {ms_InternalEditHeaders!.Count} levels");
		}

		return true;
	}
#endif // CAN_MODIFY_INTERNALS

	private static bool CheckAndAddManuallyAddedLevelProgress(out bool bRegistryModified)
	{
		Debug.Assert(IsDynamicRegistryLoaded());

		if (!MakeSureFolderExists(PathManager.LevelProgressFolderPath))
		{
			bRegistryModified = true;
			return false;
		}

		using var dir = Godot.DirAccess.Open(PathManager.LevelProgressFolderPath);

		bRegistryModified = false;
		var diskLvNames = dir.GetFiles()
			.Where(static fn => fn.EndsWith(PathManager.LevelProgressFileExtension))
			.Select(static fn => fn[..^PathManager.LevelProgressFileExtension.Length]);
		foreach (var diskLvName in diskLvNames)
		{
			if (!ms_PlayHeaders.ContainsKey(diskLvName))
			{
				WritePlayHeader(diskLvName, false);
				Debug.PrintWarning($"Progress for level '{diskLvName}' was added manually it seems");
				bRegistryModified = true;
			}
		}
		foreach (var regLvName in ms_PlayHeaders.Keys.ToArray())
		{
			if (!diskLvNames.Contains(regLvName))
			{
				Debug.PrintWarning($"Progress for level '{regLvName}' was deleted manually it seems");
				DeletePlayHeader(regLvName);
				bRegistryModified = true;
			}
		}

		if (bRegistryModified)
		{
			Debug.PrintVerbose($"Now dynamic registry has progress for a total of {ms_PlayHeaders!.Count} levels");
		}

		return true;
	}

	#endregion .Registries
	#region .Serialization

	private static JsonElement SerializeStaticRegistryToElement()
	{
		var data = new StaticRegistryFileSerializationData
		{
			Version = CurrentVersion,
			InternalLevelEditHeaders = [.. ms_InternalEditHeaders.Values],
		};
		return Serializer.SerializeToElement(data);
	}

	private static void DeserializeStaticRegistry(string infoStr)
	{
		ms_InternalEditHeaders ??= [];
		ms_InternalEditHeaders.Clear();
		var data = Serializer.Deserialize<StaticRegistryFileSerializationData>(infoStr);
		foreach (var header in data.InternalLevelEditHeaders)
		{
			ms_InternalEditHeaders.Add(header.Name, header);
		}
	}

	private static JsonElement SerializeDynamicRegistryToElement()
	{
		var data = new DynamicRegistrySerializationData
		{
			Version = CurrentVersion,
			PlayHeaders = [.. ms_PlayHeaders.Values],
		};
		return Serializer.SerializeToElement(data);
	}

	private static void DeserializeDynamicRegistry(string infoStr)
	{
		ms_PlayHeaders ??= [];
		ms_PlayHeaders.Clear();
		var data = Serializer.Deserialize<DynamicRegistrySerializationData>(infoStr);
		foreach (var header in data.PlayHeaders)
		{
			ms_PlayHeaders.Add(header.Name, header);
		}
	}

	#endregion .Serialization
	#region .General Helpers

	/// <summary>
	/// If it was deleted by the user somehow, this creates it as Godot does not create folders implicitly when opening
	/// save files.
	/// This returns <see langword="false"/> when creating the folder fails.
	/// </summary>
	private static bool MakeSureFolderExists(string folderPath)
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
	#region .Inner Classes

	public record struct EditHeader
	{
		public required string Name;
		public required string Hash;
		public required bool IsVerified;
	}

	public record struct PlayHeader
	{
		public required string Name;
		public required bool IsPassed;
	}

	/// <summary>
	/// Updated only during development.
	/// </summary>
	private struct StaticRegistryFileSerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required EditHeader[] InternalLevelEditHeaders;
	}

	/// <summary>
	/// Updated all the time unlike <see cref="StaticRegistryFileSerializationData"/>.
	/// </summary>
	private struct DynamicRegistrySerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required PlayHeader[] PlayHeaders;
	}

	#endregion .Inner Classes
}
