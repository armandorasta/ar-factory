using Godot;
using System;

namespace ArFactory;

public sealed partial class EditorSelectMenuElem : Godot.Button
{
	#region .Nodes

	[NodePath("%TitleLabel")]
	public Godot.Label TitleLabel = null!;
	[NodePath("%IdLabel")]
	public Godot.Label IdLabel = null!;

	[NodePath("%DelButt")]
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
	public LevelId LevId { get; private set; }

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		DelButt.Pressed += OnDelButt_Pressed;
		Pressed += OnPressed;

		VerifiedLabel.Hide();
	}

	public void SetupAfterReady(LevelId lvid)
	{
		Debug.Assert(GetParent() is not null);
		SetLevelId(lvid);
		SyncWithRegistry();
	}

	public void SyncWithRegistry()
	{
		SetLevelName(SaveManager.StatReg.GetName(LevId));
		SetVerified(SaveManager.StatReg.IsVerified(LevId));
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
		SceneManager.MoveToEditingExistingInternalLevel(LevId);
	}

	private void SetLevelId(LevelId lvid)
	{
		LevId = lvid;
		IdLabel.Text = lvid.ToString();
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
