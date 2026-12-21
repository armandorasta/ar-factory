using System;
using System.Collections.Generic;
using System.IO;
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
	/// - External level progress.

	public const string InternalSaveFolderPath = "res://save";
	public const string ExternalSaveFolderPath = "user://save";
	public const string InternalLevelsFolderPath = $"{InternalSaveFolderPath}/levels";
	public const string UserLevelsFolderPath = $"{ExternalSaveFolderPath}/user levels";
	public const string LevelFileExtension = ".json";
	public const string LevelProgressFileExtension = ".prog.json";

	public const string StaticSaveFilePath = $"{InternalSaveFolderPath}/_Registery_.json";
	public const string DynamicSaveFilePath = $"{ExternalSaveFolderPath}/_Registery_.json";
	public const string LevelProgressFolderPath = $"{ExternalSaveFolderPath}/progress";

	public static string InternalLevelNameToPath(string lvName)
		=> $"{InternalLevelsFolderPath}/{lvName}{LevelFileExtension}";

	public static string UserLevelNameToPath(string lvName)
		=> $"{UserLevelsFolderPath}/{lvName}{LevelFileExtension}";

	public static string LevelNameToProgressFilePath(string lvName)
		=> $"{LevelProgressFolderPath}/{lvName}{LevelProgressFileExtension}";

	#endregion .Level
}