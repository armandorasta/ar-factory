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
#if TEST
		// Otherwise you get that error with parent busy adding and removing children and stuff...
		Callable.From(() => SceneManager.MoveToTestHandlerScene(GetTree()))
			.CallDeferred();
#endif // .TEST

		EditButt.Pressed += () => SceneManager.MoveToEditorSelectMenu(GetTree());
		PlayButt.Pressed += () => SceneManager.MoveToPlaySelectMenu(GetTree());
		QuitButt.Pressed += () => SceneManager.QuitGame(GetTree());

		SaveManager.LoadEverything();
	}
}