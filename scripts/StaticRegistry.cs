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
/// functions like <see cref="HasId"/> only check internal levels and <see cref="RegisterNew"/> only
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

	public bool HasId(LevelId lvid)
	{
		return m_Headers.ContainsKey(lvid);
	}

	public static bool IsValidLevelName(string lvName) => lvName.IsValidFileName();

	public bool HasName(string lvName)
	{
		return m_Headers.Values.Any(h => h.Name == lvName);
	}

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

	public bool IsReqLevel(LevelId currLvId, LevelId reqLvId)
	{
		Debug.Assert(HasId(currLvId));
		Debug.Assert(HasId(reqLvId));
		return GetReqLevels(currLvId).Contains(reqLvId);
	}


	public IEnumerable<LevelId> GetReqLevels(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		return m_Headers[lvid].ReqLevels;
	}

	public int GetEmailCount(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		return m_Headers[lvid].Emails.Count;
	}

	public EmailInfo GetEmail(LevelId lvid, int index)
	{
		Debug.Assert(HasId(lvid));
		Debug.Assert(0 <= index && index < GetEmailCount(lvid));
		return m_Headers[lvid].Emails[index];
	}

	/// <summary>
	/// Returns the id of the level.<br/>
	/// Use <see cref="RegisterWithSpecificId"/> if you want to manually specify the id.
	/// </summary>
	public LevelId RegisterNew(string lvName) => RegisterWithSpecificId(lvName, GenerateId());

	/// <summary>
	/// Use this when you want to specify the id yourself, otherwise just use <see cref="RegisterNew"/>.
	/// </summary>
	public LevelId RegisterWithSpecificId(string lvName, LevelId lvid)
	{
		Debug.Assert(!HasId(lvid));
		Debug.Assert(!HasName(lvName));
		Debug.PrintVerbose($"Registering new level {FmtLvName(lvid, lvName)}");
		m_Headers.Add(lvid, new() { LevId = lvid, Name = lvName });
		return lvid;
	}


	public void Unregister(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		Debug.PrintVerbose($"Unregistering level {FmtLvName(lvid)}");
		m_Headers.Remove(lvid);
	}

	public void SetVerified(LevelId lvid, bool bVerified)
	{
		Debug.Assert(HasId(lvid));
		m_Headers[lvid].IsVerified = bVerified;
	}

	public void SetHash(LevelId lvid, string hash)
	{
		Debug.Assert(HasId(lvid));
		m_Headers[lvid].Hash = hash;
	}

	public void ClearReqLevels(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		m_Headers[lvid].ReqLevels.Clear();
	}

	public void AddReqLevel(LevelId currLvId, LevelId reqLvId)
	{
		Debug.Assert(!IsReqLevel(currLvId, reqLvId));
		Debug.Assert(!IsReqLevel(reqLvId, currLvId)); // No cycles!!!
		m_Headers[currLvId].ReqLevels.Add(reqLvId);
	}

	public void RemoveReqLevel(LevelId currLvId, LevelId reqLvId)
	{
		Debug.Assert(IsReqLevel(currLvId, reqLvId));
		m_Headers[currLvId].ReqLevels.Remove(reqLvId);
	}

	public void ClearEmails(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		m_Headers[lvid].Emails.Clear();
	}

	public void PushBackEmail(LevelId lvid, EmailInfo email)
	{
		Debug.Assert(HasId(lvid));
		m_Headers[lvid].Emails.Add(email);
	}

	public void PopBackEmail(LevelId lvid)
	{
		Debug.Assert(HasId(lvid));
		Debug.Assert(GetEmailCount(lvid) > 0);
		var emails = m_Headers[lvid].Emails;
		emails.RemoveAt(emails.Count - 1);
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
				RegisterWithSpecificId(diskLvName, disklvid);
				Debug.PrintWarning($"Level '{diskLvName}' with id {disklvid} was added manually it seems");
				bRegistryModified = true;
			}
		}

		foreach (var header in m_Headers.Values.ToArray())
		{
			if (!fileNames.Contains(PathManager.GenerateLevelFileName(header.LevId, header.Name)))
			{
				Debug.PrintWarning($"Level {FmtLvName(header.LevId)} was deleted manually it seems");
				Unregister(header.LevId);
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

	private static string FmtLvName(LevelId lvid, string? lvName = null, int slotIndex = -1) =>
		SaveManager.FmtLvName(lvid, lvName, slotIndex);

	#endregion .Loading and Saving
	#region .Inner Classes

	/// <summary>
	/// The core info of this is the id, other stuff are kept there for quick access without having to load the ENTIRE 
	/// level.
	/// Everything here shows up in the <see cref="EditorSelectMenu"/> in some way.
	/// </summary>
	private record EditHeader
	{
		[JsonInclude] public required LevelId LevId;
		[JsonInclude] public required string Name;
		[JsonInclude] public string Hash = SaveManager.DefaultHash;
		[JsonInclude] public bool IsVerified = false;
		/// <summary>
		/// Levels have to be passed for this level to show in the menu.<br/>
		/// This has to be in the header since it is edited in the select menu.
		/// </summary>
		[JsonInclude] public List<LevelId> ReqLevels = [];
		[JsonInclude] public List<EmailInfo> Emails = [];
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