using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Godot;

namespace ArFactory;

public static class PathManager
{
	#region .Scenes

	public const string EditorScenePath = "uid://klsj0xfb4qp2";
	public const string MainMenuScenePath = "uid://dhhto25kxu7ou";
	public const string EditorSelectMenuScenePath = "uid://k52jlmlygu0k";
	public const string PlaySelectMenuScenePath = "uid://bqy6i0q3by1qo";
	public const string TestHandlerScenePath = "uid://c0ui7qr3tkv1i";

	public const string UNBinScenePath = "uid://cd2tfygwms3sj";
	public const string UNBranchScenePath = "uid://clavmrbij5nx3";
	public const string UNClonerScenePath = "uid://br8ke48d0qnr6";
	public const string UNCombinerScenePath = "uid://11uh28tktvc1";
	public const string UNDemanderScenePath = "uid://bphindl43xahl";
	public const string UNPlatformScenePath = "uid://bqqdrsmg1jayh";
	public const string UNSliderScenePath = "uid://knx24ed2y4xy";
	public const string UNSupplierScenePath = "uid://dmn4mwly6oqh5";
	public const string UNUpdaterScenePath = "uid://cuiklwu3pepi8";

	public const string EditorSelectMenuElemScenePath = "uid://cqgaahd23eygu";
	public const string PlaySelectMenuElemScenePath = "uid://c4deptbm8lhb5";

	public const string SelectionPanelScenePath = "uid://0k2hqs0jlujs";

	#endregion .Scenes
	#region .Sprites

	public const string UNBinSpritePath = "uid://bet3fwwk1rtv0";
	public const string UNBranchSpritePath = "uid://c3msqm21kifbu";
	public const string UNClonerSpritePath = "uid://5sx6s3h31nch";
	public const string UNCombinerSpritePath = "uid://qxafac5nyuxe";
	public const string UNDemanderSpritePath = "uid://cx16bnx8m4co";
	// public const string UNPlatformSpritePath = "";
	public const string UNSliderSpritePath = "uid://b34och1pif20w";
	public const string UNSupplierSpritePath = "uid://bo8wn87npegaj";
	public const string UNUpdaterSpritePath = "uid://c8uuervigh84k";

	#endregion .Sprites
	#region .Level

	/// Internal stuff will be immutable in the exported game, so only the internal levels themselves are gonna be 
	/// stored there.
	/// External stuff are mutable, so basically everything besides internal levels:
	/// - Internal level progress.
	/// - External levels.
	// - External level progress.

	/// <summary>
	/// Save folder for stuff that don't change in producation.
	/// </summary>
	public const string InternalSaveFolderPath = "res://save";
	/// <summary>
	/// Save folder for stuff that change constantly in producation.
	/// </summary>
	public const string ExternalSaveFolderPath = "user://save";
	/// <summary>
	/// Folder where all the internal levels go, that is assuming user levels are actually gonna exist.
	/// </summary>
	public const string InternalLevelsFolderPath = $"{InternalSaveFolderPath}/levels";
	/// <summary>
	/// Folder where all the user levels go, assuming these actually become a thing.
	/// </summary>
	public const string UserLevelsFolderPath = $"{ExternalSaveFolderPath}/user levels";
	/// <summary>
	/// The dot is included!
	/// </summary>
	public const string LevelFileExtension = ".json";
	/// <summary>
	/// The dot is included!
	/// </summary>
	public const string LevelProgressFileExtension = ".prog.json";

	public const string StaticRegistryFilePath = $"{InternalSaveFolderPath}/_Registery_.json";
	public const string DynamicRegistryFilePath = $"{ExternalSaveFolderPath}/_Registery_.json";
	public const string LevelProgressFolderPath = $"{ExternalSaveFolderPath}/progress";

	public static string GenerateLevelFileName(int lvId, string lvName) =>
		$"lv[{lvName}]{lvId}{LevelFileExtension}";

	public static string GenerateLevelProgressFileName(int lvId, string lvName)
		=> $"prog[{lvName}]{lvId}{LevelProgressFileExtension}";

	public static string GenerateLevelPath(int lvId, string lvName)
		=> $"{InternalLevelsFolderPath}/{GenerateLevelFileName(lvId, lvName)}";

	public static string GenerateLevelProgressPath(int lvId, string lvName)
		=> $"{LevelProgressFolderPath}/{GenerateLevelProgressFileName(lvId, lvName)}";

	/// <summary>
	/// This does not validate the level name.
	/// </summary>
	public static bool TryParseLevelFileName(string lvFileName, out int lvId, out string lvName) =>
		TryParseFileName(lvFileName, $"""lv\[(.+?)\](.+?)\{LevelFileExtension}""", out lvId, out lvName);

	/// <summary>
	/// This does not validate the level name.
	/// </summary>
	public static bool TryParseLevelProgressFileName(string lvFileName, out int lvId, out string lvName) =>
		TryParseFileName(lvFileName, $"""prog\[(.+?)\](.+?)\{LevelProgressFileExtension}""", out lvId, out lvName);

	private static bool TryParseFileName(string lvFileName, string pattern, out int lvId, out string lvName)
	{
		var match = Regex.Match(lvFileName, pattern);
		if (!match.Success)
		{
			lvId = StaticRegistry.InvalidId;
			lvName = "";
			return false;
		}

		lvName = match.Groups[1].Value;

		if (!int.TryParse(match.Groups[2].Value, out lvId))
		{
			return false;
		}

		Debug.Assert(SaveManager.StatReg.IsValidLevelName(lvName));
		return true;
	}

	// public static string InternalLevelNameToPath(string lvName)
	// 	=> $"{InternalLevelsFolderPath}/{lvName}{LevelFileExtension}";

	// public static string UserLevelNameToPath(string lvName)
	// 	=> $"{UserLevelsFolderPath}/{lvName}{LevelFileExtension}";

	// public static string LevelNameToProgressFilePath(string lvName)
	// 	=> $"{LevelProgressFolderPath}/{lvName}{LevelProgressFileExtension}";

	#endregion .Level
}