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

	[NodePath("%VerifiedLabel")]
	public Godot.Label VerifiedLabel = null!;
	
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

		VerifiedLabel.Hide();
	}

	public void SetupAfterReady(string lvName, bool bVerified)
	{
		SetLevelName(lvName);
		SetVerified(bVerified);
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

	private void SetVerified(bool bVerified)
	{
		VerifiedLabel.Visible = bVerified;
	}

	private void OnDelButt_Pressed()
	{
		LevelDeleted?.Invoke(this);
	}
}
