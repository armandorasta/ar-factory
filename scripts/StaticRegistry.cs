using ArFactory.Serialization;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArFactory;

/// <summary>
/// Can only be mutated during dev, and is read-only in production. <br/>
/// This thing only has info about internal levels that come with the game and nothing else, so 
/// functions like <see cref="HasId"/> only check internal levels and <see cref="Register"/> only
/// registers a new internal level.
/// </summary>
public class StaticRegistry
{
	/// <summary>
	/// Internal levels only.
	/// </summary>
	private Dictionary<LevelId, EditHeader> m_Headers = null!;
	private int m_NextAvailableId = LevelId.MinValue;

	#region .General Interface

	public bool HasId(LevelId lvid) => m_Headers.ContainsKey(lvid);
	public static bool IsValidLevelName(string lvName) => lvName.IsValidFileName();

	public bool HasName(string lvName) => m_Headers.Values.Any(h => h.Name == lvName);

	public bool IsVerified(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		return m_Headers[lvid].IsVerified;
	}

	public string GetName(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		return m_Headers[lvid].Name;
	}

	public string GetHash(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		return m_Headers[lvid].Hash;
	}

	/// <summary>
	/// Returns the id of the level.
	/// </summary>
	public LevelId Register(string lvName)
	{
		Debug.Assert(!HasName(lvName));

		var lvid = GenerateId();
		Debug.PrintVerbose($"Registering new level '{lvName}' with new id {lvid}");
		WriteHeader(lvid, lvName, SaveManager.DefaultHash, false);
		return lvid;
	}

	public void Unregister(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		Debug.PrintVerbose($"Unregistering level '{GetName(lvid)}' with id {lvid}");
		DeleteHeader(lvid);
	}

	public void SetVerified(LevelId lvid, bool bVerified)
	{
		Debug.Assert(HasId(lvid));
		WriteHeader(lvid, GetName(lvid), GetHash(lvid), bVerified);
	}

	public void SetHash(LevelId lvid, string hash)
	{
		Debug.Assert(HasId(lvid));
		WriteHeader(lvid, GetName(lvid), hash, IsVerified(lvid));
	}

	public IEnumerable<LevelId> GetAllLevelIds() => m_Headers.Keys;

	#endregion .General Interface
	#region .Loading and Saving

	public bool SaveToDisk()
	{
		using var file = Godot.FileAccess.Open(PathManager.StaticRegistryFilePath, Godot.FileAccess.ModeFlags.Write);
		if (file is null)
		{
			Debug.PrintError($"Could not open static save at: {PathManager.StaticRegistryFilePath}");
			return false;
		}
		return file.StoreString(Serialize());
	}

	public bool IsLoaded() => m_Headers is not null;

	public bool LoadFromDisk()
	{
		Debug.Assert(!IsLoaded());
		var filePath = PathManager.StaticRegistryFilePath;
		if (!Godot.FileAccess.FileExists(PathManager.StaticRegistryFilePath))
		{
			Debug.PrintWarning($"Tried to load static save file at '{filePath}', but there wasn't any; starting fresh");
			return false;
		}

		Debug.PrintInfo($"Loading static save file '{filePath}'...");
		var fileContents = Godot.FileAccess.GetFileAsString(PathManager.StaticRegistryFilePath);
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
		var fileNames = dir.GetFiles();
		foreach (var fileName in fileNames)
		{
			if (!System.IO.Path.HasExtension(PathManager.LevelFileExtension))
			{
				continue;
			}

			if (!PathManager.TryParseLevelFileName(fileName, out var disklvid, out var diskLvName))
			{
				Debug.PrintVerbose($"Found invalid level file name: {fileName}");
				continue;
			}

			if (!HasId(disklvid))
			{
				if (!StaticRegistry.IsValidLevelName(diskLvName))
				{
					diskLvName = "INVALID_LV_NAME";
				}
				WriteHeader(disklvid, diskLvName, SaveManager.DefaultHash, false);
				Debug.PrintWarning($"Level '{diskLvName}' with id {disklvid} was added manually it seems");
				bRegistryModified = true;
			}
		}

		foreach (var header in m_Headers.Values.ToArray())
		{
			if (!fileNames.Contains(PathManager.GenerateLevelFileName(header.LevId, header.Name)))
			{
				Debug.PrintWarning($"Level '{header.Name}' with id {header.LevId} was deleted manually it seems");
				DeleteHeader(header.LevId);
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

	private LevelId GenerateId() => new(m_NextAvailableId++);

	/// <summary>
	/// Adds a new element, or overrides the old one.
	/// </summary>
	private void WriteHeader(LevelId lvid, string lvName, string hash, bool bVerified)
	{
		Debug.Assert(hash.Length is 16);
		Debug.Assert(!string.IsNullOrEmpty(lvName));
		m_Headers[lvid] = new EditHeader { LevId = lvid, Name = lvName, Hash = hash, IsVerified = bVerified };
	}

	/// <summary>
	/// Adds a new element, or does nothing if the element was already there.
	/// </summary>
	private bool TryWriteHeader(LevelId lvid, string lvName, string hash, bool bVerified)
	{
		return m_Headers.TryAdd(lvid, new() { LevId = lvid, Name = lvName, Hash = hash, IsVerified = bVerified });
	}

	private void DeleteHeader(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		m_Headers.Remove(lvid);
	}

	private void Deserialize(string infoStr)
	{
		var data = Serializer.Deserialize<StaticRegistrySerializationData>(infoStr);
		m_NextAvailableId = Math.Clamp(data.NextAvailableId, LevelId.MinValue, LevelId.MaxValue);

		m_Headers ??= [];
		m_Headers.Clear();
		foreach (var header in data.InternalLevelEditHeaders)
		{
			m_Headers.Add(header.LevId, header);
		}
	}

	private JsonElement SerializeToElement() =>
		Serializer.SerializeToElement(GenerateSerializationData());

	private string Serialize() =>
		Serializer.Serialize(GenerateSerializationData());

	private StaticRegistrySerializationData GenerateSerializationData()
	{
		return new()
		{
			Version = SaveManager.CurrentVersion,
			NextAvailableId = m_NextAvailableId,
			InternalLevelEditHeaders = [.. m_Headers.Values],
		};
	}

	#endregion .Loading and Saving
	#region .Inner Classes

	/// <summary>
	/// The core info of this is the id, other stuff are kept there for quick access without having to load the ENTIRE 
	/// level.
	/// Name and IsVerified is for display in the editor menu.
	/// Hash is for checking when we load the level from the user prespective.
	/// </summary>
	public record struct EditHeader
	{
		[JsonInclude] public required LevelId LevId;
		[JsonInclude] public required string Name;
		[JsonInclude] public required string Hash;
		[JsonInclude] public required bool IsVerified;
	}

	/// <summary>
	/// Updated only during development.
	/// </summary>
	private struct StaticRegistrySerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required int NextAvailableId;
		[JsonInclude] public required EditHeader[] InternalLevelEditHeaders;
	}

	#endregion .Inner Classes
}