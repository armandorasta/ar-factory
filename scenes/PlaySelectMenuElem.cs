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

	public event Action<LevelId> Selected = null!;

	public string LevelName => TitleLabel.Text;
	public LevelId LevId { get; private set; }

	public override void _Ready()
	{
		void InvokeSelectedEvent() => Selected(LevId);

		this.BindNodesUsingReflection();
		Pressed += InvokeSelectedEvent;
		PassedLabel.Hide();
	}

	public void SyncWithRegistry()
	{
		SetLevelName(SaveManager.StatReg.GetName(LevId));
		// TODO: update this when you figure it out!
		// SetPassed(SaveManager.DynReg.IsPassed(...));
	}

	public void SetupAfterReady(LevelId lvid)
	{
		Debug.Assert(GetParent() is not null);
		SetLevelId(lvid);
		SyncWithRegistry();
	}

	private void SetLevelId(LevelId lvid)
	{
		LevId = lvid;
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
