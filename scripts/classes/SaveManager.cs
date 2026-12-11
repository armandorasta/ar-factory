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
	// private static Dictionary<string, PlayHeader> ms_PlayHeaders = null!;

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
		Write(lvName, false);
	}

	public static void DeleteInternalLevel(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		Debug.PrintVerbose($"Deleting level '{lvName}'");
		Delete(lvName);
	}

	public static void SetInternalLevelVerified(string lvName, bool bVerified)
	{
		Debug.Assert(IsInternalLevel(lvName));
		Write(lvName, bVerified);
	}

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
	public static bool LoadInternalLevelFromDisk(Editor editor, string? filePath = null)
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

		editor.World.Clear();
		Debug.PrintVerbose("Cleared the world");

		try 
		{ 
			editor.Deserialize(fileContents); 
		}
		catch (JsonException)
		{
			Debug.PrintError($"Could not deserialize level '{filePath}' because type seems to have been updated");
			return false;
		}

		return true;
	}

	public static bool SaveRegistryToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.InternalRegisteryPath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open level registery at: {PathManager.InternalRegisteryPath}");
			return false;
		}
		return file.StoreString(Serializer.Serialize(SerializeToElement()));
	}

	/// <summary>
	/// Returns <see langword="true"/> when there's a need to save; usually due to levels added manuanlly not through
	/// the game UI.<br/>
	/// I don't wanna call <see cref="SaveRegistryToDisk"/> from within <see cref="LoadRegistryFromDisk"/>, that clearly looks like a
	/// bad idea.<br/>
	/// <b>IT THROWS WHEN SOMETHING GOES WRONG</b>
	/// </summary>
	public static bool LoadRegistryFromDisk()
	{
		if (ms_InternalEditHeaders is not null)
		{
			return false;
		}

		if (Godot.FileAccess.FileExists(PathManager.InternalRegisteryPath))
		{
			Debug.PrintInfo("Loading save file...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.InternalRegisteryPath);
			Deserialize(fileContents);
		}
		else
		{
			Debug.PrintWarning("Tried to load save file, but there wasn't any; starting fresh");
			ms_InternalEditHeaders = [];
		}

		var dir = Godot.DirAccess.Open(PathManager.InternalLevelsFolderPath);
		Debug.Assert(dir is not null, Godot.DirAccess.GetOpenError().ToString());
		var bNeedToSave = CheckAndAddManuallyAddedLevels(dir);
		Debug.PrintVerbose($"Main level registry has a total of {ms_InternalEditHeaders!.Count} levels");
		return bNeedToSave;
	}

	public static IEnumerable<EditHeader> GetDevHeadersIter()
	{
		return ms_InternalEditHeaders.Values;
	}

	/// <summary>
	/// Adds a new element, or overrides the old one.
	/// </summary>
	private static void Write(string lvName, bool bVerified)
	{
		ms_InternalEditHeaders[lvName] = new EditHeader { Name = lvName, IsVerified = bVerified };
	}

	/// <summary>
	/// Adds a new element, or does nothing if the element was already there.
	/// </summary>
	private static bool TryWrite(string lvName, bool bVerified)
	{
		return ms_InternalEditHeaders.TryAdd(lvName, new() { Name = lvName, IsVerified = bVerified });
	}

	private static void Delete(string lvName)
	{
		Debug.Assert(IsInternalLevel(lvName));
		ms_InternalEditHeaders.Remove(lvName);
	}

	/// <summary>
	/// Returns <see langword="true"/> if the registry was actually modified, 
	/// returns <see langword="false"/> when the check achieves nothing.
	/// </summary>
	private static bool CheckAndAddManuallyAddedLevels(DirAccess dir)
	{
		var bDirty = false;
		var diskLvNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var diskLvName in diskLvNames)
		{
			if (TryWrite(diskLvName, false))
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
				Delete(regLvName);
				bDirty = true;
			}
		}
		return bDirty;
	}

	#region .Serialization

	private static JsonElement SerializeInternalLevelRegistryToElement()
	{
		return Serializer.SerializeToElement(new InternalLevelRegistrySerializationData
		{
			Headers = [.. ms_InternalEditHeaders.Values],
		});
	}

	private static void DerserializeInternalLevelRegistry(JsonElement elem)
	{
		var data = Serializer.Deserialize<InternalLevelRegistrySerializationData>(elem);
		foreach (var header in data.Headers)
		{
			ms_InternalEditHeaders.Add(header.Name, header);
		}
	}
	
	private static JsonElement SerializeToElement()
	{
		var data = new SaveFileSerializationData
		{ 
			Version = CurrentVersion,
			InternalLevelRegistryElem = SerializeInternalLevelRegistryToElement(),
		};
		return Serializer.SerializeToElement(data);
	}

	private static void Deserialize(string infoStr)
	{
		ms_InternalEditHeaders ??= [];
		ms_InternalEditHeaders.Clear();
		var data = Serializer.Deserialize<SaveFileSerializationData>(infoStr);
		DerserializeInternalLevelRegistry(data.InternalLevelRegistryElem);
	}

	#endregion .Serialization
	#region .Inner Classes

	private struct InternalLevelRegistrySerializationData
	{
		[JsonInclude] public required EditHeader[] Headers;
	}

	public record struct EditHeader
	{
		public required string Name;
		public required bool IsVerified;
	}

	public record struct PlayHeader
	{
		public required string Name;
		public required bool IsDone;
	}

	private struct SaveFileSerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required JsonElement InternalLevelRegistryElem;
	}

	#endregion .Inner Classes
}
