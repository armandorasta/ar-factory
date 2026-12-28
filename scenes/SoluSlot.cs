using Godot;
using System;

namespace ArFactory;

public partial class SoluSlot : Godot.Button
{
	[NodePath("%TitleLabel")] public Godot.Label TitleLabel = null!;
	[NodePath("%PassedLabel")] public Godot.Label PassedLabel = null!;

	public static SoluSlot Instantiate() => SceneManager.SoluSlotScene.Instantiate<SoluSlot>();

	public int Index { get; private set; }

	public event Action<int> Selected = null!;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
	}

	public override void _Pressed() => Selected(Index);

	public void SetupAfterReady(int index)
	{
		Debug.Assert(GetParent() is not null);
		Index = index;
	}

	public void SelectLevel(LevelId lvid)
	{
		TitleLabel.Text = SaveManager.DynReg.GetSlotTitle(lvid, Index);
		PassedLabel.Text = SaveManager.DynReg.IsSlotPassed(lvid, Index) ? "✅" : "";
	}
}
