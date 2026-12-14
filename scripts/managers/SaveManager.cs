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
		filePath ??= editor.ProgressFilePath;
		Debug.Assert(IsProgressRegistered(filePath));
		throw new NotImplementedException();
	}

	public static bool LoadLevelProgressFromDisk(Editor editor, string? filePath = null)
	{
		filePath ??= editor.ProgressFilePath;
		Debug.Assert(IsProgressRegistered(filePath));
		throw new NotImplementedException();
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
		return SaveRegistryToDisk();
	}

	/// <summary>
	/// Editor must be inside the tree and fully initialized before you call this!
	/// </summary>
	public static bool LoadInternalLevelFromDisk(Editor editor, string? filePath, string? progFilePath)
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
				Debug.PrintWarning($"Something happaned while loading file: {filePath}");
				return false;
			}
		}

		editor.World.Clear();
		Debug.PrintVerbose("Cleared the world");

		try { editor.Deserialize(fileContents, progFileContents); }
		catch (JsonException)
		{
			Debug.PrintError($"Could not deserialize level '{filePath}' because type seems to have been updated");
			return false;
		}

		return true;
	}

	#endregion .Level Structure

	public static bool SaveRegistryToDisk()
	{
		if (!SaveStaticSaveToDisk()) { return false; }
		if (!SaveDynamicSaveToDisk()) { return false; }
		return true;
	}

	/// <summary>
	/// Returns <see langword="true"/> when there's a need to save; usually due to levels added manuanlly not through
	/// the game UI.<br/>
	/// I don't wanna call <see cref="SaveRegistryToDisk"/> from within <see cref="LoadEverythingFromDisk"/>, that 
	/// clearly looks like a bad idea.<br/>
	/// <b>IT THROWS WHEN SOMETHING GOES WRONG</b>
	/// </summary>
	public static bool LoadEverythingFromDisk()
	{
		var res = LoadStaticSaveFromDisk();
		LoadDynamicSaveFromDisk();
		return res;
	}

	private static bool SaveStaticSaveToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.StaticSaveFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open static save at: {PathManager.StaticSaveFilePath}");
			return false;
		}
		return file.StoreString(Serializer.Serialize(SerializeStaticSaveToElement()));
	}

	private static bool SaveDynamicSaveToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.DynamicSaveFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open dynamic save at: {PathManager.DynamicSaveFilePath}");
			return false;
		}
		return file.StoreString(Serializer.Serialize(SerializeDynamicSaveToElement()));
	}

	private static bool LoadStaticSaveFromDisk()
	{
		if (ms_InternalEditHeaders is not null)
		{
			return false;
		}

		if (Godot.FileAccess.FileExists(PathManager.StaticSaveFilePath))
		{
			Debug.PrintInfo("Loading static save file...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.StaticSaveFilePath);
			DeserializeStaticSave(fileContents);
		}
		else
		{
			Debug.PrintWarning("Tried to load static save file, but there wasn't any; starting fresh");
			ms_InternalEditHeaders = [];
		}

		var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		Debug.Assert(dir is not null, Godot.DirAccess.GetOpenError().ToString());
		var bNeedToSave = CheckAndAddManuallyAddedInternalLevels(dir);
		Debug.PrintVerbose($"Internal level registry has a total of {ms_InternalEditHeaders!.Count} levels");
		return bNeedToSave;
	}

	private static void LoadDynamicSaveFromDisk()
	{
		if (ms_PlayHeaders is not null)
		{
			return;
		}

		if (Godot.FileAccess.FileExists(PathManager.DynamicSaveFilePath))
		{
			Debug.PrintInfo("Loading dynamic save file...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.DynamicSaveFilePath);
			DeserializeDynamicSave(fileContents);
		}
		else
		{
			Debug.PrintWarning("Tried to load dynamic save file, but there wasn't any; starting fresh");
			ms_PlayHeaders = [];
		}

		var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		Debug.Assert(dir is not null, Godot.DirAccess.GetOpenError().ToString());
		Debug.PrintVerbose($"Dynamic registry has progress for a total of {ms_PlayHeaders!.Count} levels");
	}

	/// <summary>
	/// Returns <see langword="true"/> if the registry was actually modified, 
	/// returns <see langword="false"/> when the check achieves nothing.
	/// </summary>
	private static bool CheckAndAddManuallyAddedInternalLevels(DirAccess dir)
	{
		var bDirty = false;
		var diskLvNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var diskLvName in diskLvNames)
		{
			if (TryWriteInternalEditHeader(diskLvName, false))
			{
				Debug.PrintWarning($"Level '{diskLvName}' was added manually it seems");
				bDirty = true;
			}
		}
		foreach (var regLvName in ms_InternalEditHeaders.Keys.ToArray())
		{
			if (!diskLvNames.Contains(regLvName))
			{
				Debug.PrintWarning($"Level '{regLvName}' was deleted manually it seems");
				DeleteInternalEditHeader(regLvName);
				bDirty = true;
			}
		}
		return bDirty;
	}

	#region .Serialization

	private static JsonElement SerializeStaticSaveToElement()
	{
		var data = new StaticSaveFileSerializationData
		{
			Version = CurrentVersion,
			InternalLevelEditHeaders = [.. ms_InternalEditHeaders.Values],
		};
		return Serializer.SerializeToElement(data);
	}

	private static void DeserializeStaticSave(string infoStr)
	{
		ms_InternalEditHeaders ??= [];
		ms_InternalEditHeaders.Clear();
		var data = Serializer.Deserialize<StaticSaveFileSerializationData>(infoStr);
		foreach (var header in data.InternalLevelEditHeaders)
		{
			ms_InternalEditHeaders.Add(header.Name, header);
		}
	}

	private static JsonElement SerializeDynamicSaveToElement()
	{
		var data = new DynamicSaveSerializationData
		{
			Version = CurrentVersion,
			PlayHeaders = [.. ms_PlayHeaders.Values],
		};
		return Serializer.SerializeToElement(data);
	}

	private static void DeserializeDynamicSave(string infoStr)
	{
		ms_PlayHeaders ??= [];
		ms_PlayHeaders.Clear();
		var data = Serializer.Deserialize<DynamicSaveSerializationData>(infoStr);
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

	private struct StaticSaveFileSerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required EditHeader[] InternalLevelEditHeaders;
	}

	private struct DynamicSaveSerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required PlayHeader[] PlayHeaders;
	}

	#endregion .Inner Classes
}
