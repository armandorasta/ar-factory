using Godot;
using System;

namespace ArFactory;

public partial class AddReqLevelDialogElem : Godot.Button
{
	[NodePath("%TitleLabel")] public Godot.Label TitleLabel = null!;
	[NodePath("%IdLabel")] public Godot.Label IdLabel = null!;

	public static AddReqLevelDialogElem Instantiate() =>
		SceneManager.AddReqLevelDialogElemScene.Instantiate<AddReqLevelDialogElem>();

	public event Action<LevelId> Selected = null!;

	public string LevelName => TitleLabel.Text;
	public LevelId LevId { get; private set; }

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
	}

	public void SetupAfterReady(LevelId lvid)
	{
		SetLevelId(lvid);
		SetLevelName(SaveManager.StatReg.GetName(lvid));
	}

	private void SetLevelId(LevelId lvid)
	{
		LevId = lvid;
		IdLabel.Text = lvid.ToString();
	}

	private void SetLevelName(string lvName)
	{
		Debug.Assert(StaticRegistry.IsValidLevelName(lvName));
		TitleLabel.Text = lvName;
	}

	public override void _Pressed()
	{
		Selected(LevId);
	}
}
