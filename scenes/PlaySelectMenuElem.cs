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
	public int LevelId { get; private set; }

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		Pressed += OnPressed;

		PassedLabel.Hide();
	}

	public void SetupAfterReady(int lvId, bool bPassed)
	{
		SetLevelId(lvId);
		SetLevelName(SaveManager.StatReg.GetName(lvId));
		SetPassed(bPassed);
	}

	private void OnPressed()
	{
		SceneManager.MoveToPlayingLevel(LevelId);
	}

	private void SetLevelId(int lvId)
	{
		Debug.Assert(SaveManager.StatReg.IsValidId(lvId));
		LevelId = lvId;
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
