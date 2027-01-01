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
	public const int SlotCount = 4;

	public static bool IsValidSlotIndex(int slotIndex) => slotIndex is >= 0 and < SlotCount;


	private Dictionary<LevelId, PlayHeader> m_PlayHeaders = null!;
	private readonly List<SolutionSlotInfo> m_SolutionSlots = [];


	public bool IsLoaded() => m_PlayHeaders is not null;

	public bool LoadFromDisk()
	{
		Debug.Assert(!IsLoaded());

		InitSolutionSlots();

		var gloPath = ProjectSettings.GlobalizePath(PathManager.DynamicRegistryFilePath);
		if (!Godot.FileAccess.FileExists(PathManager.DynamicRegistryFilePath))
		{
			Debug.PrintWarning($"Tried to load dynamic save file '{gloPath}', but there wasn't any; starting fresh");
			return false;
		}

		Debug.PrintInfo($"Loading dynamic save file '{gloPath}'...");
		var fileContents = Godot.FileAccess.GetFileAsString(PathManager.DynamicRegistryFilePath);
		Debug.Assert(fileContents is not null, Godot.FileAccess.GetOpenError().ToString());
		try { Deserialize(fileContents); }
		catch (JsonException ex)
		{
			Debug.PrintError($"Could not dynamic registry '{gloPath}' with error:\n{ex.Message}");
			return false;
		}

		Debug.PrintVerbose($"Dynamic registry has progress for a total of {m_PlayHeaders!.Count} levels");
		return true;
	}

	private void InitSolutionSlots()
	{
		for (var i = 0; i < SlotCount; ++i)
		{
			m_SolutionSlots.Add(new() { Title = $"Slot {i + 1}" });
		}
	}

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

	public void StartFromZero()
	{
		m_PlayHeaders = [];
	}

	public bool SyncWithDisk(out bool bRegistryModified)
	{
		Debug.Assert(IsLoaded());

		Debug.PrintVerbose("Syncing dynamic registry with disk...");
		if (!SaveManager.MakeSureFolderExists(PathManager.LevelSolutionFolderPath))
		{
			bRegistryModified = true;
			return false;
		}

		bRegistryModified = false;
		using var dir = Godot.DirAccess.Open(PathManager.LevelSolutionFolderPath);
		var fileNames = dir.GetFiles();
		foreach (var fileName in fileNames)
		{
			if (!System.IO.Path.HasExtension(PathManager.SolutionFileExtension))
			{
				continue;
			}

			if (!PathManager.TryParseSolutionFileName(fileName,
				out var diskLvId, out var diskLvName, out var diskSlotIndex))
			{
				Debug.PrintVerbose($"Found invalid level progress file name: {fileName}");
				continue;
			}
			if (!HasSolutionId(diskLvId))
			{
				Debug.Assert(diskLvName == SaveManager.StatReg.GetName(diskLvId));
				Debug.PrintWarning(
					$"Progress for level {SaveManager.FmtLvName(diskLvId, diskLvName, diskSlotIndex)}"
					+ " was added manually it seems");
				RegisterSolution(diskLvId);
				bRegistryModified = true;
			}
		}

		foreach (var header in m_PlayHeaders.Values.ToArray())
		{
			if (!SaveManager.StatReg.HasId(header.LevId)) // Does the level itself actually exist?
			{
				Debug.PrintWarning($"Level with id {header.LevId} was deleted manually it seems");
				UnregisterSolution(header.LevId);
				bRegistryModified = true;
				continue;
			}

			for (var si = 0; si < header.Slots.Count; ++si)
			{
				if (!header.Slots[si].IsPopulated)
				{
					continue;
				}

				var regLvName = SaveManager.StatReg.GetName(header.LevId);
				if (!fileNames.Contains(PathManager.GenerateSolutionFileName(header.LevId, regLvName, si)))
				{
					Debug.PrintWarning(
						$"Progress for level {SaveManager.FmtLvName(header.LevId, regLvName, si)} was deleted manually it seems");
					header.Slots[si] = header.Slots[si] with { IsPassed = false, IsPopulated = false };
					bRegistryModified = true;
				}
			}
		}

		if (bRegistryModified)
		{
			Debug.PrintVerbose($"Now dynamic registry has progress for a total of {m_PlayHeaders.Count} levels");
		}

		return true;
	}

	private string Serialize() => Serializer.Serialize(GetSerializationData());
	private JsonElement SerializeToElement() => Serializer.SerializeToElement(GetSerializationData());

	private DynamicRegistrySerializationData GetSerializationData()
	{
		return new()
		{
			Version = SaveManager.CurrentVersion,
			PlayHeaders = [.. m_PlayHeaders.Values],
		};
	}

	private void Deserialize(string infoStr)
	{
		m_PlayHeaders ??= [];
		m_PlayHeaders.Clear();
		var data = Serializer.Deserialize<DynamicRegistrySerializationData>(infoStr);
		foreach (var header in data.PlayHeaders)
		{
			m_PlayHeaders.Add(header.LevId, header);
		}
	}

	#endregion .Loading and Saving
	#region .General Interface

	public bool HasSolutionId(LevelId lvid)
	{
		return m_PlayHeaders.ContainsKey(lvid);
	}

	/// <summary>
	/// This checks for a flag inside the header, if the header itself doesn't exist, this crashes immediately.
	/// </summary>
	public bool IsPassedOnceBefore(LevelId lvid)
	{
		Debug.Assert(HasSolutionId(lvid));
		return m_PlayHeaders[lvid].IsPassed;
	}

	public bool IsSlotPopulated(LevelId lvid, int slotIndex)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		return m_PlayHeaders[lvid].Slots[slotIndex].IsPopulated;
	}

	public bool IsSlotPassed(LevelId lvid, int slotIndex)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		return m_PlayHeaders[lvid].Slots[slotIndex].IsPassed;
	}

	public string GetSlotTitle(LevelId lvid, int slotIndex)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		return m_PlayHeaders[lvid].Slots[slotIndex].Title;
	}


	public void RegisterSolution(LevelId lvid)
	{
		Debug.PrintVerbose($"Registering progress for level with id {lvid}");
		Debug.Assert(!HasSolutionId(lvid));
		m_PlayHeaders.Add(lvid, new PlayHeader(lvid));
	}

	public void UnregisterSolution(LevelId lvid)
	{
		Debug.PrintVerbose($"Unregistering progress for level with id {lvid}");
		Debug.Assert(HasSolutionId(lvid));
		m_PlayHeaders.Remove(lvid);
	}

	public void SetPassedOnceBefore(LevelId lvid, bool bPassedOnceBefore)
	{
		Debug.Assert(HasSolutionId(lvid));
		m_PlayHeaders[lvid].IsPassed = bPassedOnceBefore;
	}

	public void SetSlotPopulated(LevelId lvid, int slotIndex, bool bPopulated)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		var slots = m_PlayHeaders[lvid].Slots;
		slots[slotIndex] = slots[slotIndex] with { IsPopulated = bPopulated };
	}

	public void SetSlotPassed(LevelId lvid, int slotIndex, bool bPassed)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		Debug.Assert(IsSlotPopulated(lvid, slotIndex) is true); // Can't pass a non-existing level can ya?
		var slots = m_PlayHeaders[lvid].Slots;
		slots[slotIndex] = slots[slotIndex] with { IsPassed = bPassed };
	}

	public void SetSlotTitle(LevelId lvid, int slotIndex, string tit)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		var slots = m_PlayHeaders[lvid].Slots;
		slots[slotIndex] = slots[slotIndex] with { Title = tit };
	}

	public void ResetSlot(LevelId lvid, int slotIndex)
	{
		Debug.Assert(HasSolutionId(lvid));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		var slots = m_PlayHeaders[lvid].Slots;
		slots[slotIndex] = slots[slotIndex] with { IsPassed = false };
	}

	#endregion .General Interface
	#region .Inner Classes

	public record struct SolutionSlotInfo()
	{
		[JsonInclude] public required string Title;
		[JsonInclude] public bool IsPopulated = false;
		[JsonInclude] public bool IsPassed = false;
	}

	/// <summary>
	/// This one is much lighter than <see cref="EditHeader"/> because we just look up the stuff there immediately xd.
	/// </summary>
	private record PlayHeader
	{
		[JsonInclude] public LevelId LevId = LevelId.Invalid;
		/// <summary>
		/// This has nothing to do with the slots, as soon as the player passes the level once, this
		/// flag is set and stays that way unless the player resets the game progress.
		/// </summary>
		[JsonInclude] public bool IsPassed = false;
		[JsonInclude] public List<SolutionSlotInfo> Slots = [];

		/// <summary>
		/// Should be used by the JSON serializer only.
		/// </summary>
		public PlayHeader() { }

		public PlayHeader(LevelId lvid) : this()
		{
			LevId = lvid;
			for (var i = 0; i < SlotCount; ++i)
			{
				Slots.Add(new() { Title = $"Slot #{i + 1}" });
			}
		}
	}

	/// <summary>
	/// Updated all the time in production unlike <see cref="StaticRegistrySerializationData"/>.
	/// </summary>
	private record struct DynamicRegistrySerializationData
	{
		[JsonInclude] public required int Version;
		[JsonInclude] public required PlayHeader[] PlayHeaders;
	}

	#endregion .Inner Classes
}
