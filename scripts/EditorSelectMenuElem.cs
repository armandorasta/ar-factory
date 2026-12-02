using Godot;
using System;

namespace ArFactory;

public sealed partial class EditorSelectMenuElem : Godot.Panel
{
	#region .Nodes

	[NodePath("MarCon/VBox/TopHBox/TitleMarCon/TitleLabel")]
	public Godot.Label TitleLabel = null!;
	[NodePath("MarCon/VBox/ProgLabel")]
	public Godot.Label ProgLabel = null!;
	[NodePath("MarCon/VBox/TopHBox/DelButt")]
	public Godot.Button DelButt = null!;
	
	#endregion .Nodes
	#region .Events
	public event Action<EditorSelectMenuElem>? LevelDeleted;
	#endregion .Events

	public string LevelName => TitleLabel.Text;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();		
		DelButt.Pressed += OnDelButt_Pressed;
	}

	public void SetupAfterReady(string lvName, bool bDone)
	{
		SetLevelName(lvName);
		if (lvName is PathManager.AutoSaveLevelName)
		{
			DelButt.Hide();
		}

		SetDone(bDone);
	}

	public override void _GuiInput(InputEvent ev)
	{
		if (ev is InputEventMouseButton { Pressed: true, ButtonMask: MouseButtonMask.Left })
    	{
			SceneManager.MoveToEditingExistingLevel(GetTree(), LevelName);
		}
	}

	public bool IsDone() => ProgLabel.Text is "✅";

	private void SetDone(bool bDone)
	{
		ProgLabel.Text = bDone ? "✅" : "❌";
	}

	private void SetLevelName(string newName)
	{
		TitleLabel.Text = newName;
	}

	private void OnDelButt_Pressed()
	{
		Debug.Assert(LevelName is not PathManager.AutoSaveLevelName);

		var lvPath = PathManager.LevelNameToPath(LevelName);
		Godot.OS.MoveToTrash(ProjectSettings.GlobalizePath(lvPath));
		LevelDeleted?.Invoke(this);
	}
}
