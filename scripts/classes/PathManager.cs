using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace ArFactory;

public static class PathManager
{
	#region .Scenes
	
	public const string EditorScenePath = "res://scenes/Editor.tscn";
	public const string MainMenuScenePath = "res://scenes/MainMenu.tscn";
	public const string EditorSelectMenuScenePath = "res://scenes/EditorSelectMenu.tscn";
	public const string TestHandlerScenePath = "res://scenes/TestHandler.tscn";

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
	
	public const string SaveFolderPath = "res://save";
	public const string BuiltInLevelsFolderPath = $"{SaveFolderPath}/levels";
	public const string UserLevelsFolderPath = $"{SaveFolderPath}/user levels";
	public const string LevelFileExtension = ".json";

	public const string BuiltInLevelRegisteryPath = $"{SaveFolderPath}/_Registery_.json";

	// public const string AutoSaveLevelName = "_Auto_";
	// public static readonly string AutoSaveFilePath = LevelNameToPath(AutoSaveLevelName);

	public static string BuiltInLevelNameToPath(string lvName)
	{
		return $"{BuiltInLevelsFolderPath}/{lvName}{LevelFileExtension}";
	}

	#endregion .Level
}