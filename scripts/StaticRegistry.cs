using ArFactory.Serialization;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

/// <summary>
/// Can only be mutated during dev, and is read-only in production. <br/>
/// This thing only has info about internal levels that come with the game and nothing else, so 
/// functions like <see cref="Has"/> only check internal levels and <see cref="Register"/> only
/// registers a new internal level.
/// </summary>
public class StaticRegistry
{
	/// <summary>
	/// Internal levels only.
	/// </summary>
	private Dictionary<string, EditHeader> m_Headers = null!;

	#region .General Interface

	public bool Has(string lvName)
	{
		return m_Headers.ContainsKey(lvName);
	}

	public bool IsVerified(string lvName)
	{
		Debug.Assert(Has(lvName));
		return m_Headers[lvName].IsVerified;
	}

	public string GetHash(string lvName)
	{
		Debug.Assert(Has(lvName));
		return m_Headers[lvName].Hash;
	}

	public void Register(string lvName)
	{
		Debug.Assert(!Has(lvName));
		Debug.PrintVerbose($"Registering new level '{lvName}'");
		WriteHeader(lvName, SaveManager.DefaultHash, false);
	}

	public void Delete(string lvName)
	{
		Debug.Assert(Has(lvName));
		Debug.PrintVerbose($"Deleting level '{lvName}'");
		DeleteHeader(lvName);
	}

	public void SetVerified(string lvName, bool bVerified)
	{
		Debug.Assert(Has(lvName));
		WriteHeader(lvName, GetHash(lvName), bVerified);
	}

	public void SetHash(string lvName, string hash)
	{
		Debug.Assert(Has(lvName));
		WriteHeader(lvName, hash, IsVerified(lvName));
	}

	public IEnumerable<EditHeader> GetEditHeadersIter()
	{
		return m_Headers.Values;
	}

	#endregion .General Interface
	#region .Loading and Saving

	public bool SaveToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.StaticSaveFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open static save at: {PathManager.StaticSaveFilePath}");
			return false;
		}
		return file.StoreString(Serialize());
	}

	public bool IsLoaded() => m_Headers is not null;

	public bool LoadFromDisk()
	{
		Debug.Assert(!IsLoaded());
		var filePath = PathManager.StaticSaveFilePath;
		if (!Godot.FileAccess.FileExists(PathManager.StaticSaveFilePath))
		{
			Debug.PrintWarning($"Tried to load static save file at '{filePath}', but there wasn't any; starting fresh");
			return false;
		}

		Debug.PrintInfo($"Loading static save file '{filePath}'...");
		var fileContents = Godot.FileAccess.GetFileAsString(PathManager.StaticSaveFilePath);
		Debug.Assert(fileContents is not null, Godot.FileAccess.GetOpenError().ToString());
		try { Deserialize(fileContents); }
		catch (JsonException ex)
		{
			Debug.PrintError($"Could not deserialize static registry with error:\n{ex.Message}");
			return false;
		}

		Debug.PrintVerbose($"Internal level registry has a total of {m_Headers.Count} levels");
		return true;
	}

#if CAN_MODIFY_INTERNALS
	public void StartFromZero()
	{
		m_Headers = [];
	}
#endif

#if CAN_MODIFY_INTERNALS
	/// <summary>
	/// Returns <see langword="false"/> when the folder for internal levels is not there, and creating it failed as well.
	/// </summary>
	public bool SyncWithDisk(out bool bRegistryModified)
	{
		Debug.Assert(IsLoaded());

		if (!SaveManager.MakeSureFolderExists(PathManager.InternalLevelsFolderPath))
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
			if (!m_Headers.ContainsKey(diskLvName))
			{
				WriteHeader(diskLvName, SaveManager.DefaultHash, false);
				Debug.PrintWarning($"Level '{diskLvName}' was added manually it seems");
				bRegistryModified = true;
			}
		}
		foreach (var regLvName in m_Headers.Keys.ToArray())
		{
			if (!diskLvNames.Contains(regLvName))
			{
				Debug.PrintWarning($"Level '{regLvName}' was deleted manually it seems");
				DeleteHeader(regLvName);
				bRegistryModified = true;
			}
		}

		if (bRegistryModified)
		{
			Debug.PrintVerbose($"Now static registry has progress for a total of {m_Headers.Count} levels");
		}

		return true;
	}
#endif // CAN_MODIFY_INTERNALS

	/// <summary>
	/// Adds a new element, or overrides the old one.
	/// </summary>
	private void WriteHeader(string lvName, string hash, bool bVerified)
	{
		Debug.Assert(hash.Length is 16);
		m_Headers[lvName] = new EditHeader { Name = lvName, Hash = hash, IsVerified = bVerified };
	}

	/// <summary>
	/// Adds a new element, or does nothing if the element was already there.
	/// </summary>
	private bool TryWriteHeader(string lvName, string hash, bool bVerified)
	{
		return m_Headers.TryAdd(lvName, new() { Name = lvName, Hash = hash, IsVerified = bVerified });
	}

	private void DeleteHeader(string lvName)
	{
		Debug.Assert(Has(lvName));
		m_Headers.Remove(lvName);
	}

	private void Deserialize(string infoStr)
	{
		m_Headers ??= [];
		m_Headers.Clear();
		var data = Serializer.Deserialize<StaticRegistryFileSerializationData>(infoStr);
		foreach (var header in data.InternalLevelEditHeaders)
		{
			m_Headers.Add(header.Name, header);
		}
	}

	private JsonElement SerializeToElement() =>
		Serializer.SerializeToElement(GenerateSerializationData());

	private string Serialize() =>
		Serializer.Serialize(GenerateSerializationData());

	private StaticRegistryFileSerializationData GenerateSerializationData()
	{
		return new StaticRegistryFileSerializationData
		{
			Version = SaveManager.CurrentVersion,
			InternalLevelEditHeaders = [.. m_Headers.Values],
		};
	}

	#endregion .Loading and Saving
	#region .Inner Classes

	public record struct EditHeader
	{
		public required string Name;
		public required string Hash;
		public required bool IsVerified;
	}

	/// <summary>
	/// Updated only during development.
	/// </summary>
	private struct StaticRegistryFileSerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required EditHeader[] InternalLevelEditHeaders;
	}

	#endregion .Inner Classes
}