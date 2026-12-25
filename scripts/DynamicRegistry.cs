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
	private Dictionary<int, PlayHeader> m_PlayHeaders = null!;

	#region .Loading and Saving

	/// <summary>
	/// Dynamic registry contains level progress, and generally all the stuff that can change while playing the game
	/// after it's shipped.
	/// </summary>
	public bool SaveToDisk()
	{
		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicRegistryFilePath);
		Debug.PrintInfo($"Saving dynamic save to: '{gloPath}'...");

		if (!SaveManager.MakeSureFolderExists(PathManager.ExternalSaveFolderPath))
		{
			return false;
		}

		using var file = Godot.FileAccess.Open(PathManager.DynamicRegistryFilePath, Godot.FileAccess.ModeFlags.Write);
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

		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicRegistryFilePath);
		if (!Godot.FileAccess.FileExists(PathManager.DynamicRegistryFilePath))
		{
			Debug.PrintWarning($"Tried to load dynamic save file '{gloPath}', but there wasn't any; starting fresh");
			return false;
		}

		Debug.PrintInfo($"Loading dynamic save file '{gloPath}'...");
		var fileContents = Godot.FileAccess.GetFileAsString(PathManager.DynamicRegistryFilePath);
		Debug.Assert(fileContents is not null, Godot.FileAccess.GetOpenError().ToString());
		try { DeserializeDynamicRegistry(fileContents); }
		catch (JsonException ex)
		{
			Debug.PrintError($"Could not dynamic registry '{gloPath}' with error:\n{ex.Message}");
			return false;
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

		bRegistryModified = false;
		using var dir = Godot.DirAccess.Open(PathManager.LevelProgressFolderPath);
		var fileNames = dir.GetFiles();
		foreach (var fileName in fileNames)
		{
			if (!System.IO.Path.HasExtension(PathManager.LevelProgressFileExtension))
			{
				continue;
			}

			var baseName = System.IO.Path.GetFileNameWithoutExtension(fileName);
			if (!PathManager.TryParseLevelProgressFileName(baseName, out var lvId, out var diskLvName))
			{
				Debug.PrintVerbose($"Found invalid level progress file name: {baseName}");
				continue;
			}
			if (!HasLevelProgressId(lvId))
			{
				WriteHeader(lvId, false);
				Debug.PrintWarning($"Progress for level '{diskLvName}' with id {lvId} was added manually it seems");
				bRegistryModified = true;
			}
		}

		foreach (var header in m_PlayHeaders.Values.ToArray())
		{
			if (!SaveManager.StatReg.HasId(header.Id)) // Does the level itself actually exist?
			{
				Debug.PrintWarning($"Level with id {header.Id} was deleted manually it seems, removing its progress as well");
				DeleteHeader(header.Id);
				bRegistryModified = true;
				continue;
			}

			var regLvName = SaveManager.StatReg.GetName(header.Id);
			if (!fileNames.Contains(PathManager.GenerateLevelProgressFileName(header.Id, regLvName)))
			{
				Debug.PrintWarning($"Progress for level '{regLvName}' with id {header.Id} was deleted manually it seems;"
					+ " removing it from registry...");
				DeleteHeader(header.Id);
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

	private string Serialize() => Serializer.Serialize(GetSerializationData());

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
			m_PlayHeaders.Add(header.Id, header);
		}
	}

	#endregion .Loading and Saving
	#region .General Interface

	public bool HasLevelProgressId(int lvId)
	{
		return m_PlayHeaders.ContainsKey(lvId);
	}

	public bool IsPassed(int lvId)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		return m_PlayHeaders[lvId].IsPassed;
	}

	public void RegisterLevelProgress(int lvId)
	{
		Debug.Assert(!HasLevelProgressId(lvId));
		WriteHeader(lvId, false);
	}

	public void DeleteLevelProgress(int lvId) => DeleteHeader(lvId);

	public void SetPassed(int lvId, bool bPassed)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		WriteHeader(lvId, bPassed);
	}

	private void WriteHeader(int lvId, bool bPassed)
	{
		m_PlayHeaders[lvId] = new PlayHeader { Id = lvId, IsPassed = bPassed };
	}

	private bool TryWriteHeader(int lvId, bool bVerified)
	{
		return m_PlayHeaders.TryAdd(lvId, new() { Id = lvId, IsPassed = bVerified });
	}

	private void DeleteHeader(int lvId)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		m_PlayHeaders.Remove(lvId);
	}

	#endregion .General Interface
	#region .Inner Classes

	/// <summary>
	/// This one is much lighter than <see cref="EditHeader"/> because we just look up the stuff there immediately xd.
	/// </summary>
	public record struct PlayHeader
	{
		[JsonInclude] public required int Id;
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
