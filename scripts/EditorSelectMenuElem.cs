using Godot;
using System;

namespace ArFactory;

public sealed partial class EditorSelectMenuElem : Godot.Panel
{
	#region .Nodes
	public Godot.Label TitleLabel = null!;
	public Godot.Label ProgLabel = null!;
	#endregion .Nodes

	public string LevelName => TitleLabel.Text;

	public override void _EnterTree()
	{
		TitleLabel = GetNode<Godot.Label>("MarCon/VBox/TitleMarCon/TitleLabel");
		ProgLabel = GetNode<Godot.Label>("MarCon/VBox/ProgLabel");
	}

	public override void _Ready()
	{
		SetDone(false);
	}

	public override void _Input(InputEvent ev)
	{
		if (ev is InputEventMouseButton { Pressed: true, ButtonMask: MouseButtonMask.Left })
    	{
			SceneManager.MoveToEditingExistingLevel(GetTree(), LevelName);
		}
	}

	public bool IsDone() => ProgLabel.Text is "✅";

	public void SetLevelName(string newName)
	{
		TitleLabel.Text = newName;
	}

	public void SetDone(bool bDone)
	{
		ProgLabel.Text = bDone ? "✅" : "❌";
	}
}
