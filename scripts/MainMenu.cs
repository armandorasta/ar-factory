using Godot;
using System;

namespace ArFactory;

public partial class MainMenu : Godot.Control
{
	#region .Nodes
	
	[NodePath("HBoxContainer/MarginContainer/Panel/CenterContainer/VBoxContainer/EditButt")]
	public Godot.Button EditButt = null!;
	
	[NodePath("HBoxContainer/MarginContainer/Panel/CenterContainer/VBoxContainer/PlayButt")]
	public Godot.Button PlayButt = null!;

	[NodePath("HBoxContainer/MarginContainer/Panel/CenterContainer/VBoxContainer/QuitButt")]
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
		if (SaveManager.LoadRegistryFromDisk())
		{
			SaveManager.SaveRegistryToDisk();
		}

		EditButt.Pressed += OnEditButt_Pressed;
		PlayButt.Pressed += OnPlayButt_Pressed;
		QuitButt.Pressed += OnQuitButt_Pressed;
	}

	private void OnEditButt_Pressed()
	{
		SceneManager.MoveToEditorSelectMenu(GetTree());
	}

	private void OnPlayButt_Pressed()
	{
		Debug.Assert(false, "No play yet");
	}

	private void OnQuitButt_Pressed()
	{
		SceneManager.QuitGame(GetTree());
	}
}