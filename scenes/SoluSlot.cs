using Godot;
using System;

namespace ArFactory;

public partial class SoluSlot : Godot.Button
{
	[NodePath("%TitleLabel")] public Godot.Label TitleLabel = null!;
	[NodePath("%PassedLabel")] public Godot.Label PassedLabel = null!;
	[NodePath("%CopyButt")] public Godot.Button CopyButt = null!;
	[NodePath("%DelButt")] public Godot.Button DelButt = null!;
	[NodePath("%AddButt")] public Godot.Button AddButt = null!;

	public static SoluSlot Instantiate() => SceneManager.SoluSlotScene.Instantiate<SoluSlot>();

	public int Index { get; private set; }

	public event Action<SoluSlot> Added = null!;
	public event Action<SoluSlot> Selected = null!;
	public event Action<SoluSlot> Deleted = null!;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		AddButt.Pressed += OnAddButt_Pressed;
		CopyButt.Pressed += OnCopyButt_Pressed;
		DelButt.Pressed += OnDelButt_Pressed;
	}

	public void SetupAfterReady(int index)
	{
		Debug.Assert(GetParent() is not null);
		Index = index;
	}

	/// <summary>
	/// Use this to sync the entire visual aspect with the state of the game.
	/// </summary>
	public void SelectLevel(LevelId lvid)
	{
		if (SaveManager.DynReg.IsSlotPopulated(lvid, Index))
		{
			Disabled = false;
			DelButt.Show();
			AddButt.Hide();
			PassedLabel.Show();
		}
		else
		{
			Disabled = true;
			DelButt.Hide();
			AddButt.Show();
			PassedLabel.Hide();
		}

		TitleLabel.Text = SaveManager.DynReg.GetSlotTitle(lvid, Index);
		PassedLabel.Text = SaveManager.DynReg.IsSlotPassed(lvid, Index) ? "✅" : "";
	}

	public override void _Pressed()
	{
		Selected(this);
	}

	private void OnAddButt_Pressed() => Added(this);
	private void OnDelButt_Pressed() => Deleted(this);

	private void OnCopyButt_Pressed()
	{
		Debug.PrintError("Copying is not yet implemented");
	}

}
