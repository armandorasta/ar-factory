using Godot;
using System;

namespace ArFactory;

public sealed partial class EditorSelectMenuElem : Godot.Button
{
	#region .Nodes

	[NodePath("MarCon/TopHBox/TitleMarCon/TitleLabel")]
	public Godot.Label TitleLabel = null!;
	
	[NodePath("MarCon/TopHBox/DelButt")]
	public Godot.Button DelButt = null!;
	
	#endregion .Nodes
	#region .Events

	public event Action<EditorSelectMenuElem>? LevelDeleted;
	
	#endregion .Events


	public static EditorSelectMenuElem Instantiate()
		=> SceneManager.EditorSelectMenuElemScene.Instantiate<EditorSelectMenuElem>();

	public string LevelName => TitleLabel.Text;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();		
		DelButt.Pressed += OnDelButt_Pressed;
		Pressed += OnPressed;
	}

	public void SetupAfterReady(string lvName, bool bDone)
	{
		SetLevelName(lvName);
	}

	// public override void _GuiInput(InputEvent ev)
	// {
	// 	if (ev is InputEventMouseButton { Pressed: true, ButtonMask: MouseButtonMask.Left })
    // 	{
	// 		SceneManager.MoveToEditingExistingLevel(GetTree(), LevelName);
	// 	}
	// }
	private void OnPressed()
	{
		SceneManager.MoveToEditingExistingLevel(GetTree(), LevelName);
	}

	private void SetLevelName(string newName)
	{
		TitleLabel.Text = newName;
	}

	private void OnDelButt_Pressed()
	{
		LevelDeleted?.Invoke(this);
		var lvPath = PathManager.InternalLevelNameToPath(LevelName);
		Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(lvPath));
	}
}
