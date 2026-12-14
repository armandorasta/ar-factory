using Godot;
using System;

namespace ArFactory;

public sealed partial class PlaySelectMenuElem : Godot.Button
{
	#region .Nodes

	[NodePath("%TitleLabel")]
	public Godot.Label TitleLabel = null!;

	[NodePath("%PassedLabel")]
	public Godot.Label PassedLabel = null!;

	#endregion .Nodes


	public static PlaySelectMenuElem Instantiate()
		=> SceneManager.PlaySelectMenuElemScene.Instantiate<PlaySelectMenuElem>();

	public string LevelName => TitleLabel.Text;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		Pressed += OnPressed;

		PassedLabel.Hide();
	}

	public void SetupAfterReady(string lvName, bool bPassed)
	{
		SetLevelName(lvName);
		SetPassed(bPassed);
	}

	private void OnPressed()
	{
		SceneManager.MoveToPlayingLevel(GetTree(), LevelName);
	}

	private void SetLevelName(string newName)
	{
		TitleLabel.Text = newName;
	}

	private void SetPassed(bool bPassed)
	{
		PassedLabel.Visible = bPassed;
	}
}
