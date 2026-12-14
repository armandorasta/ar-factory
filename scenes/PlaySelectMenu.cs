using Godot;

namespace ArFactory;

public partial class PlaySelectMenu : Godot.Control
{
	#region .Nodes

	[NodePath("%BackButt")]
	public Godot.Button BackButt = null!;

	[NodePath("VBox/HBox/LvPanel/ScrollCon/LvVBox")]
	public Godot.VBoxContainer LvVBox = null!;

	[NodePath("%DialPanel")]
	public Godot.Panel DialPanel = null!;

	#endregion .Nodes


	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		LoadFromDisk();

		BackButt.Pressed += () => SceneManager.MoveToMainMenu(GetTree());
		DialPanel.Hide();
		DialPanel.MouseFilter = MouseFilterEnum.Stop;
		DialPanel.GuiInput += ev =>
		{
			if (ev is InputEventMouseButton mev && (mev.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0)
			{
				DialPanel.Hide();
			}
		};
	}

	#region .Signal Handlers

	private void OnNewLevelDial_Canceled()
	{
		DialPanel.Hide();
	}

	#endregion .Signal Handlers
	#region .Misc

	private void LoadFromDisk()
	{
		foreach (var lv in SaveManager.GetInternalLevelEditHeadersIter())
		{
			if (lv.IsVerified)
			{
				var lvElem = PlaySelectMenuElem.Instantiate();
				LvVBox.AddChild(lvElem);
				lvElem.SetupAfterReady(lv.Name, false);
			}
		}
	}

	#endregion .Misc
}