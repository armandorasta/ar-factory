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
	private List<SolutionSlot> m_SolutionSlots = [];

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
		try { DeserializeDynamicRegistry(fileContents); }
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
			m_SolutionSlots.Add(new() { Title = $"Slot {i + 1}", IsPassed = false });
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

			if (!PathManager.TryParseLevelProgressFileName(fileName, out var lvId, out var diskLvName))
			{
				Debug.PrintVerbose($"Found invalid level progress file name: {fileName}");
				continue;
			}
			if (!HasLevelProgressId(lvId))
			{
				Debug.PrintWarning($"Progress for level '{diskLvName}' with id {lvId} was added manually it seems");
				RegisterLevelSolution(lvId);
				bRegistryModified = true;
			}
		}

		foreach (var header in m_PlayHeaders.Values.ToArray())
		{
			if (!SaveManager.StatReg.HasId(header.LevId)) // Does the level itself actually exist?
			{
				Debug.PrintWarning($"Level with id {header.LevId} was deleted manually it seems");
				UnregisterLevelSolution(header.LevId);
				bRegistryModified = true;
				continue;
			}

			var regLvName = SaveManager.StatReg.GetName(header.LevId);
			if (!fileNames.Contains(PathManager.GenerateLevelProgressFileName(header.LevId, regLvName)))
			{
				Debug.PrintWarning($"Progress for level '{regLvName}' with id {header.LevId} was deleted manually it seems");
				UnregisterLevelSolution(header.LevId);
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
			m_PlayHeaders.Add(header.LevId, header);
		}
	}

	#endregion .Loading and Saving
	#region .General Interface

	public bool HasLevelProgressId(LevelId lvId)
	{
		return m_PlayHeaders.ContainsKey(lvId);
	}

	public void RegisterLevelSolution(LevelId lvId)
	{
		Debug.PrintVerbose($"Registering progress for level with id {lvId}");
		Debug.Assert(!HasLevelProgressId(lvId));
		m_PlayHeaders.Add(lvId, new PlayHeader(lvId));
	}

	public void UnregisterLevelSolution(LevelId lvId)
	{
		Debug.PrintVerbose($"Unregistering progress for level with id {lvId}");
		Debug.Assert(HasLevelProgressId(lvId));
		m_PlayHeaders.Remove(lvId);
	}

	public bool IsSlotPassed(LevelId lvId, int slotIndex)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		return m_PlayHeaders[lvId].Slots[slotIndex].IsPassed;
	}

	public void SetSlotPassed(LevelId lvId, int slotIndex, bool bPassed)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		var slots = m_PlayHeaders[lvId].Slots;
		slots[slotIndex] = slots[slotIndex] with { IsPassed = bPassed };
	}

	public void SetSlotTitle(LevelId lvId, int slotIndex, string tit)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		var slots = m_PlayHeaders[lvId].Slots;
		slots[slotIndex] = slots[slotIndex] with { Title = tit };
	}

	public void ResetSlot(LevelId lvId, int slotIndex)
	{
		Debug.Assert(HasLevelProgressId(lvId));
		Debug.Assert(IsValidSlotIndex(slotIndex));
		var slots = m_PlayHeaders[lvId].Slots;
		slots[slotIndex] = slots[slotIndex] with { IsPassed = false };
	}

	#endregion .General Interface
	#region .Inner Classes

	public record struct SolutionSlot
	{
		[JsonInclude] public string Title;
		[JsonInclude] public bool IsPassed;

		public SolutionSlot(int index, bool bPassed = false)
		{
			Title = $"Slot #{index + 1}";
			IsPassed = bPassed;
		}
	}

	/// <summary>
	/// This one is much lighter than <see cref="EditHeader"/> because we just look up the stuff there immediately xd.
	/// </summary>
	public record PlayHeader
	{
		[JsonInclude] public LevelId LevId;
		[JsonInclude] public List<SolutionSlot> Slots;

		public PlayHeader(LevelId lvId)
		{
			LevId = lvId;
			Slots = [];
			for (var i = 0; i < SlotCount; ++i)
			{
				Slots.Add(new SolutionSlot(i, false));
			}
		}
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
