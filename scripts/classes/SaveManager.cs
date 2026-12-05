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
	public static readonly int CurrentVersion = 0;

	private static Dictionary<string, DevHeader> ms_MainLevelRegistry = null!;

	public static void RegisterNewMainLevel(string lvName)
	{
		Debug.Assert(!IsMainLevelRegistered(lvName));
		Debug.PrintVerbose($"Registering new level '{lvName}'");
		Write(lvName, false);
	}

	public static bool IsMainLevelRegistered(string lvName)
	{
		return ms_MainLevelRegistry.ContainsKey(lvName);
	}

	public static bool SaveToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.BuiltInLevelRegisteryPath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open level registery at: {PathManager.BuiltInLevelRegisteryPath}");
			return false;
		}
		file.StoreString(Serializer.Serialize(SerializeToElement()));
		return true;
	}

	/// <summary>
	/// Returns <see langword="true"/> when there's a need to save; usually due to levels added manuanlly not through
	/// the game UI.<br/>
	/// I don't wanna call <see cref="SaveToDisk"/> from within <see cref="LoadFromDisk"/>, that clearly looks like a
	/// bad idea.
	/// </summary>
	public static bool LoadFromDisk()
	{
		if (ms_MainLevelRegistry is not null)
		{
			return false;
		}

		if (Godot.FileAccess.FileExists(PathManager.BuiltInLevelRegisteryPath))
		{
			Debug.PrintInfo("Loading save file...");
			var fileContents = Godot.FileAccess.GetFileAsString(PathManager.BuiltInLevelRegisteryPath);
			Deserialize(fileContents);
		}
		else
		{
			Debug.PrintWarning("Tried to load save file, but there wasn't any; starting fresh");
			ms_MainLevelRegistry = [];
		}

		var dir = Godot.DirAccess.Open(PathManager.BuiltInLevelsFolderPath);
		Debug.AssertNotNull(dir, Godot.DirAccess.GetOpenError().ToString());
		var bNeedToSave = CheckAndAddManuallyAddedLevels(dir);
		Debug.PrintVerbose($"Main level registry has a total of {ms_MainLevelRegistry!.Count} levels");
		return bNeedToSave;
	}

	public static IEnumerable<DevHeader> GetIter()
	{
		return ms_MainLevelRegistry.Values;
	}

	private static void Write(string lvName, bool bVerified)
	{
		Debug.Assert(!IsMainLevelRegistered(lvName));
		ms_MainLevelRegistry.Add(lvName, new() { Name = lvName, IsVerified = bVerified });
	}

	private static bool TryWrite(string lvName, bool bVerified)
	{
		return ms_MainLevelRegistry.TryAdd(lvName, new() { Name = lvName, IsVerified = bVerified });
	}

	private static void Delete(string lvName)
	{
		Debug.Assert(IsMainLevelRegistered(lvName));
		ms_MainLevelRegistry.Remove(lvName);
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
		foreach (var regLvName in ms_MainLevelRegistry!.Keys.ToArray())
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
	
	private static JsonElement SerializeToElement()
	{
		var data = new SaveFileSerializationData { Headers = [.. ms_MainLevelRegistry.Values] };
		return Serializer.SerializeToElement(data);
	}

	private static void Deserialize(string infoStr)
	{
		ms_MainLevelRegistry ??= [];
		var data = Serializer.Deserialize<SaveFileSerializationData>(infoStr);
		foreach (var header in data.Headers)
		{
			ms_MainLevelRegistry.Add(header.Name, header);
		}
	}

	#endregion .Serialization
	#region .Inner Classes
	
	public record struct DevHeader
	{
		public required string Name;
		public required bool IsVerified;
	}

	private struct SaveFileSerializationData
	{
		[JsonInclude] public required DevHeader[] Headers;
	}

	#endregion .Inner Classes
}
