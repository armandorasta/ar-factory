using ArFactory.Serialization;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

/// <summary>
/// Manages progress, and user created levels in the future...
/// </summary>
public class DynamicRegistry
{
	private Dictionary<string, PlayHeader> m_PlayHeaders = null!;

	#region .Loading and Saving

	/// <summary>
	/// Dynamic registry contains level progress, and generally all the stuff that can change while playing the game
	/// after it's shipped.
	/// </summary>
	public bool SaveToDisk()
	{
		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicSaveFilePath);
		Debug.PrintInfo($"Saving dynamic save to: '{gloPath}'...");

		if (!SaveManager.MakeSureFolderExists(PathManager.ExternalSaveFolderPath))
		{
			return false;
		}

		using var file = Godot.FileAccess.Open(PathManager.DynamicSaveFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open dynamic save file.");
			return false;
		}
		return file.StoreString(Serialize());
	}

	public bool IsLoaded() => m_PlayHeaders is not null;

	public bool LoadFromDisk()
	{
		Debug.Assert(!IsLoaded());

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

		Debug.PrintVerbose($"Dynamic registry has progress for a total of {m_PlayHeaders!.Count} levels");
		return true;
	}

	public void StartFromZero()
	{
		m_PlayHeaders = [];
	}

	public bool SyncWithDisk(out bool bRegistryModified)
	{
		Debug.Assert(IsLoaded());

		if (!SaveManager.MakeSureFolderExists(PathManager.LevelProgressFolderPath))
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
			if (!m_PlayHeaders.ContainsKey(diskLvName))
			{
				WriteHeader(diskLvName, false);
				Debug.PrintWarning($"Progress for level '{diskLvName}' was added manually it seems");
				bRegistryModified = true;
			}
		}
		foreach (var regLvName in m_PlayHeaders.Keys.ToArray())
		{
			if (!diskLvNames.Contains(regLvName))
			{
				Debug.PrintWarning($"Progress for level '{regLvName}' was deleted manually it seems");
				DeleteHeader(regLvName);
				bRegistryModified = true;
			}
		}

		if (bRegistryModified)
		{
			Debug.PrintVerbose($"Now dynamic registry has progress for a total of {m_PlayHeaders.Count} levels");
		}

		return true;
	}

	private JsonElement SerializeDynamicRegistryToElement() =>
		Serializer.SerializeToElement(GetSerializationData());

	private string Serialize() =>
		Serializer.Serialize(GetSerializationData());

	private DynamicRegistrySerializationData GetSerializationData()
	{
		return new()
		{
			Version = SaveManager.CurrentVersion,
			PlayHeaders = [.. m_PlayHeaders.Values],
		};
	}

	private void DeserializeDynamicRegistry(string infoStr)
	{
		m_PlayHeaders ??= [];
		m_PlayHeaders.Clear();
		var data = Serializer.Deserialize<DynamicRegistrySerializationData>(infoStr);
		foreach (var header in data.PlayHeaders)
		{
			m_PlayHeaders.Add(header.Name, header);
		}
	}

	#endregion .Loading and Saving
	#region .General Interface

	public bool HasLevelProgress(string lvName)
	{
		return m_PlayHeaders.ContainsKey(lvName);
	}

	public bool IsPassed(string lvName)
	{
		Debug.Assert(HasLevelProgress(lvName));
		return m_PlayHeaders[lvName].IsPassed;
	}

	public void RegisterLevelProgress(string lvName)
	{
		Debug.Assert(!HasLevelProgress(lvName));
		WriteHeader(lvName, false);
	}

	public void DeleteLevelProgress(string lvName)
		=> DeleteHeader(lvName);

	public void SetPassed(string lvName, bool bPassed)
	{
		Debug.Assert(HasLevelProgress(lvName));
		WriteHeader(lvName, bPassed);
	}

	private void WriteHeader(string lvName, bool bVerified)
	{
		m_PlayHeaders[lvName] = new PlayHeader { Name = lvName, IsPassed = bVerified };
	}

	private bool TryWriteHeader(string lvName, bool bVerified)
	{
		return m_PlayHeaders.TryAdd(lvName, new() { Name = lvName, IsPassed = bVerified });
	}

	private void DeleteHeader(string lvName)
	{
		Debug.Assert(HasLevelProgress(lvName));
		m_PlayHeaders.Remove(lvName);
	}

	#endregion .General Interface
	#region .Inner Classes

	public record struct PlayHeader
	{
		[JsonInclude] public required string Name;
		[JsonInclude] public required bool IsPassed;
	}

	/// <summary>
	/// Updated all the time in production unlike <see cref="StaticRegistrySerializationData"/>.
	/// </summary>
	private struct DynamicRegistrySerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required PlayHeader[] PlayHeaders;
	}

	#endregion .Inner Classes
}
