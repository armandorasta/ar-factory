using ArFactory.Serialization;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

public static class SaveManager
{
	public static readonly int CurrentVersion = 1;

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

	public static void RegisterInternalLevel(string lvName)
	{
		Debug.Assert(!IsInternalLevel(lvName));
		Debug.PrintVerbose($"Registering new level '{lvName}'");
		WriteInternalEditHeader(lvName, false);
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
		WriteInternalEditHeader(lvName, bVerified);
	}

	public static IEnumerable<EditHeader> GetInternalLevelEditHeadersIter()
	{
		return ms_InternalEditHeaders.Values;
	}

	/// <summary>
	/// Adds a new element, or overrides the old one.
	/// </summary>
	private static void WriteInternalEditHeader(string lvName, bool bVerified)
	{
		ms_InternalEditHeaders[lvName] = new EditHeader { Name = lvName, IsVerified = bVerified };
	}

	/// <summary>
	/// Adds a new element, or does nothing if the element was already there.
	/// </summary>
	private static bool TryWriteInternalEditHeader(string lvName, bool bVerified)
	{
		return ms_InternalEditHeaders.TryAdd(lvName, new() { Name = lvName, IsVerified = bVerified });
	}

	private static void DeleteInternalEditHeader(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		ms_InternalEditHeaders.Remove(lvName);
	}

	#endregion .Level Header
	#region .Level Progress

	public static bool IsProgressRegistered(string lvName)
	{
		return ms_PlayHeaders.ContainsKey(lvName);
	}

	public static void RegisterProgress(string lvName)
	{
		Debug.Assert(!IsProgressRegistered(lvName));
		WritePlayHeader(lvName, false);
	}

	public static void SetLevelPassed(string lvName, bool bPassed)
	{
		Debug.Assert(IsProgressRegistered(lvName));
		WritePlayHeader(lvName, bPassed);
	}

	public static bool SaveLevelProgressToDisk(Editor editor, string? filePath = null)
	{
		Debug.Assert(IsProgressRegistered(editor.LevelName));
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

		if (!file.StoreString(Serializer.Serialize(editor.SerializeProgressToElement())))
		{
			Debug.PrintError($"StoreString failed with error: {file.GetError()}");
			return false;
		}

		SetLevelPassed(editor.LevelName, editor.IsVerified());
		return SaveDynamicRegistryToDisk();
	}

	public static bool LoadLevelProgressFromDisk(Editor editor, string? filePath = null)
	{
		Debug.Assert(IsProgressRegistered(editor.LevelName));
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

		return editor.TryDeserializeProgress(fileContents);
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
		Debug.Assert(IsInternalLevel(lvName));
		ms_PlayHeaders.Remove(lvName);
	}

	#endregion .Level Progress
	#region .Level Structure

	public static bool SaveInternalLevelToDisk(Editor editor, string? filePath = null)
	{
		filePath ??= editor.LevelFilePath;
		using var file = Godot.FileAccess.Open(filePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Save failed: couldn't open save file '{filePath}' for reading.");
			return false;
		}

		if (!file.StoreString(Serializer.Serialize(editor.SerializeToElement())))
		{
			Debug.PrintError($"StoreString failed on {filePath} with error: {file.GetError()}");
			return false;
		}

		SetInternalLevelVerified(editor.LevelName, editor.IsVerified());
		return SaveStaticRegistryToDisk();
	}

	/// <summary>
	/// Editor must be inside the tree and fully initialized before you call this!<br/>
	/// </summary>
	public static bool LoadInternalLevelForEdittingFromDisk(Editor editor, string? filePath = null)
		=> LoadInternalLevelFromDisk(editor, null, null);

	/// <summary>
	/// Editor must be inside the tree and fully initialized before you call this!<br/>
	/// </summary>
	public static bool LoadInternalLevelForSolvingFromDisk(Editor editor, string? filePath, string? progFilePath)
		=> LoadInternalLevelFromDisk(editor, filePath, progFilePath);

	/// <summary>
	/// Editor must be inside the tree and fully initialized before you call this!<br/>
	/// </summary>
	private static bool LoadInternalLevelFromDisk(Editor editor, string? filePath, string? progFilePath)
	{
		filePath ??= editor.LevelFilePath;

		if (!Godot.FileAccess.FileExists(filePath))
		{
			Debug.PrintWarning($"Couldn't find save file: {filePath}");
			return false;
		}

		var fileContents = Godot.FileAccess.GetFileAsString(filePath);
		if (string.IsNullOrEmpty(fileContents))
		{
			Debug.PrintWarning($"Something happaned while loading file: {filePath}");
			return false;
		}

		string? progFileContents = null; // No var boooo
		if (progFilePath is not null)
		{
			progFileContents = Godot.FileAccess.GetFileAsString(filePath);
			if (string.IsNullOrEmpty(progFileContents))
			{
				Debug.PrintWarning($"Something happaned while loading progress in file: {filePath}");
			}
		}

		editor.World.Clear();
		Debug.PrintVerbose("Cleared the world");

		try { editor.Deserialize(fileContents, progFileContents); }
		catch (JsonException)
		{
			Debug.PrintError($"Could not deserialize level '{filePath}', has the type been updated?");
			return false;
		}

		return true;
	}

	#endregion .Level Structure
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

	public static bool IsStaticRegistryLoaded() => ms_InternalEditHeaders is null;
	public static bool IsDynamicRegistryLoaded() => ms_PlayHeaders is null;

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
			catch (JsonException)
			{
				Debug.PrintError($"Failed to deserialize static save file; starting fresh");
				return false;
			}
		}

		Debug.PrintVerbose($"Internal level registry has a total of {ms_InternalEditHeaders!.Count} levels");
		return true;
	}

	public static bool LoadDynamicRegistryFromDisk(out bool bNeedToSave)
	{
		Debug.Assert(!IsDynamicRegistryLoaded());

		bNeedToSave = false;
		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicSaveFilePath);
		if (!Godot.FileAccess.FileExists(PathManager.DynamicSaveFilePath))
		{
			Debug.PrintWarning($"Tried to load dynamic save file '{gloPath}', but there wasn't any; starting fresh");
			StartFreshWithoutDynamicRegistry();
			bNeedToSave = true; // File doesn't exist, so undo that...
		}
		else
		{
			Debug.PrintInfo($"Loading dynamic save file '{gloPath}'...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.DynamicSaveFilePath);
			Debug.Assert(fileContents is not null, Godot.FileAccess.GetOpenError().ToString());
			try { DeserializeDynamicRegistry(fileContents); }
			catch (JsonException)
			{
				Debug.PrintError($"Failed to dynamic static save file; starting fresh");
				StartFreshWithoutDynamicRegistry();
				bNeedToSave = true; // File is currupt, so it needs to be overriden.
				return false;
			}
		}

		var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		Debug.Assert(dir is not null, Godot.DirAccess.GetOpenError().ToString());
		Debug.PrintVerbose($"Dynamic registry has progress for a total of {ms_PlayHeaders!.Count} levels");
		return true;
	}

#if CAN_MODIFY_INTERNALS
	public static void StartStaticRegistryFromScratch()
	{
		ms_InternalEditHeaders = [];
	}
#endif

	public static void StartFreshWithoutDynamicRegistry()
	{
		ms_PlayHeaders = [];
	}

	/// <summary>
	/// Returns <see langword="false"/> when the folder for internal levels is not there, and creating it failed as well.
	/// </summary>
	public static bool CheckAndAddManuallyAddedInternalLevels(out bool bNeedToSave)
	{
		if (!MakeSureFolderExists(PathManager.InternalLevelsFolderPath))
		{
			bNeedToSave = true;
			return false;
		}

		var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		// The folder HAS to be there when the game ships, 
		// otherwise the game is just broken with no way of recovery
		Debug.Assert(dir is not null, Godot.DirAccess.GetOpenError().ToString());

		bNeedToSave = false;
		var diskLvNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var diskLvName in diskLvNames)
		{
			if (TryWriteInternalEditHeader(diskLvName, false))
			{
				Debug.PrintWarning($"Level '{diskLvName}' was added manually it seems");
				bNeedToSave = true;
			}
		}
		foreach (var regLvName in ms_InternalEditHeaders.Keys.ToArray())
		{
			if (!diskLvNames.Contains(regLvName))
			{
				Debug.PrintWarning($"Level '{regLvName}' was deleted manually it seems");
				DeleteInternalEditHeader(regLvName);
				bNeedToSave = true;
			}
		}

		return true;
	}

	/// <summary>
	/// If it was deleted by the user somehow, this creates it as Godot does not create folders implicitly when opening
	/// save files.
	/// This returns <see langword="false"/> when creating the folder fails.
	/// </summary>
	private static bool MakeSureFolderExists(string folderPath)
	{
		var saveDirAbsPath = ProjectSettings.GlobalizePath(folderPath);
		if (!Godot.DirAccess.DirExistsAbsolute(saveDirAbsPath))
		{
			var res = Godot.DirAccess.MakeDirAbsolute(saveDirAbsPath);
			return res is Error.Ok;
		}
		else return true;
	}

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
	#region .Inner Classes

	public record struct EditHeader
	{
		public required string Name;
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
