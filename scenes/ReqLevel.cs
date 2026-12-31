using Godot;
using System;
using System.Data;

namespace ArFactory;

public partial class ReqLevel : Godot.Panel
{
	public static ReqLevel Instantiate() =>
		SceneManager.ReqLevelScene.Instantiate<ReqLevel>();

	[NodePath("%NameLabel")] public Godot.Label NameLabel = null!;
	[NodePath("%DelButt")] public Godot.Button DelButt = null!;


	public event Action<LevelId> Deleted = null!;

	public string LevelName => NameLabel.Text;
	public LevelId LevId { get; private set; }

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		DelButt.Pressed += () => Deleted(LevId);
	}

	public void SetupAfterReady(LevelId lvid)
	{
		Debug.Assert(GetParent() is not null);
		LevId = lvid;
		SetLevelName(SaveManager.StatReg.GetName(lvid));
	}

	public void SetLevelName(string lvName)
	{
		Debug.Assert(StaticRegistry.IsValidLevelName(lvName));
		NameLabel.Text = lvName;
	}
}
