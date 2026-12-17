using Godot;
using System;

namespace ArFactory;

public partial class MainMenu : Godot.Control
{
	#region .Nodes

	[NodePath("%EditButt")]
	public Godot.Button EditButt = null!;

	[NodePath("%PlayButt")]
	public Godot.Button PlayButt = null!;

	[NodePath("%QuitButt")]
	public Godot.Button QuitButt = null!;

	#endregion .Nodes

	public override void _EnterTree()
	{
		if (!Debug.IsInitialized())
		{
			Debug.Init(GetTree());
			Debug.Level = Debug.DebugLevel.Verbose;
		}
#if TEST
		SceneManager.MoveToTestHandlerScene(GetTree());
#else
		this.BindNodesUsingReflection();
#endif // .TEST
	}

	public override void _Ready()
	{
		if (!SaveManager.IsStaticRegistryLoaded())
		{
#if CAN_MODIFY_INTERNALS
			if (!SaveManager.LoadStaticRegistryFromDisk())
			{
				SaveManager.StartStaticRegistryFromScratch();
			}

			if (SaveManager.CheckAndAddManuallyAddedInternalLevels(out var bFoundNewLevels) && bFoundNewLevels)
			{
				SaveManager.SaveStaticRegistryToDisk();
			}
#else
			if (SaveManager.LoadStaticRegistryFromDisk(out bNeedToSave))
			{
				if (bNeedToSave)
				{
					SceneManager.QuitGame(GetTree());
					throw new InvalidProgramException("This branch should be impossible in production");
				}
			}
			else
			{
				SceneManager.QuitGame(GetTree());
				throw new CriticalException("Game internals were currupted");
			}
#endif
		}


		if (SaveManager.LoadDynamicRegistryFromDisk(out bNeedToSave) && bNeedToSave)
		{
			SaveManager.SaveDynamicRegistryToDisk();
		}

		EditButt.Pressed += () => SceneManager.MoveToEditorSelectMenu(GetTree());
		PlayButt.Pressed += () => SceneManager.MoveToPlaySelectMenu(GetTree());
		QuitButt.Pressed += () => SceneManager.QuitGame(GetTree());
	}
}