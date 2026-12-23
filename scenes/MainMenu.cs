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

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		if (!Debug.IsInitialized())
		{
			Debug.Init(GetTree());
			Debug.Level = Debug.DebugLevel.Verbose;
		}
		if (!SceneManager.IsInitialized())
		{
			SceneManager.Init(GetTree());
		}
#if TEST
		// Otherwise you get that error with parent busy adding and removing children and stuff...
		Callable.From(() => SceneManager.MoveToTestHandlerScene())
			.CallDeferred();
#endif // .TEST

		EditButt.Pressed += () => SceneManager.MoveToEditorSelectMenu();
		PlayButt.Pressed += () => SceneManager.MoveToPlaySelectMenu();
		QuitButt.Pressed += () => SceneManager.QuitGame();

		SaveManager.LoadEverything();
	}
}