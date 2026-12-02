using Godot;
using System;
using System.IO;
using System.Linq;
using GodotSharp.SourceGenerators;

namespace ArFactory;

public sealed partial class NewLevelFileDialog : Godot.Panel
{
	#region .Nodes
	
	[NodePath("VBox/MarCon/HBox/LiEd")]
	public Godot.LineEdit LiEd = null!;
	[NodePath("VBox/MarCon/HBox/CreateButt")]
	public Godot.Button CreateButt = null!;
	[NodePath("VBox/MarCon/HBox/ErrLabel")]
	public Godot.Label ErrLabel = null!;

	#endregion .Nodes

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		CreateButt.Pressed += OnCreateButt_Pressed;
		LiEd.GrabFocus();
	}

	public override void _UnhandledInput(InputEvent ev)
	{
		if (Input.IsActionJustReleased(InputManager.Names.Escape))
		{
			Hide();
		}
	}

	private void OnCreateButt_Pressed()
	{
		var txt = LiEd.Text;
		if (!txt.IsValidFileName())
		{
			ErrLabel.Text = "Invalid file name";
			GetTree().CreateTimer(2.0).Timeout += () => ErrLabel.Text = "";
			return;
		}

		SceneManager.MoveToEditingNewLevel(GetTree(), txt);
	}
}
