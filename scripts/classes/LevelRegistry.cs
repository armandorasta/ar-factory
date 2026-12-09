using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ArFactory;

public class LevelRegistry
{
	private readonly Dictionary<string, LevelHeader> m_Data = [];

	public bool Has(string lvName)
	{
		return m_Data.ContainsKey(lvName);
	}

	public bool IsVerified(string lvName)
	{
		Debug.Assert(Has(lvName));
		return m_Data[lvName].IsVerified;
	}

	public void Register(string lvName)
	{
		Debug.Assert(!Has(lvName));
		Debug.PrintVerbose($"Registering new level '{lvName}'");
		m_Data.Add(lvName, new() { Name = lvName, IsVerified = false });
	}

	public void Delete(string lvName)
	{
		Debug.Assert(Has(lvName));
		Debug.PrintVerbose($"Deleting level '{lvName}'");
		m_Data.Remove(lvName);
	}

	public void SetVerified(string lvName, bool bVerified)
	{
		Debug.Assert(Has(lvName));
		m_Data[lvName] = new() { Name = lvName, IsVerified = bVerified };
	}

	/// <summary>
	/// Returns <see langword="true"/> if the registry was actually modified, 
	/// returns <see langword="false"/> when the check achieves nothing.
	/// </summary>
	private bool CheckAndAddManuallyAddedLevels(DirAccess dir)
	{
		var bDirty = false;
		var diskLvNames = dir.GetFiles()
			.Where(fn => fn.EndsWith(PathManager.LevelFileExtension))
			.Select(fn => fn.GetBaseName());
		foreach (var diskLvName in diskLvNames)
		{
			if (m_Data.TryAdd(diskLvName, new() { Name = diskLvName, IsVerified = false }))
			{
				Debug.PrintWarning($"Level '{diskLvName}' was added manually it seems");
				bDirty = true;
			}
		}
		foreach (var regLvName in m_Data.Keys.ToArray())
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

	#region .Inner Classes
	
	private record struct LevelHeader
	{
		public required string Name;
		public required bool IsVerified;
	}

	#endregion .Inner Classes
}
