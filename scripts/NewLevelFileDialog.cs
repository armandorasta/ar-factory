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

	public event Action? Canceled;

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
		CreateButt.Pressed += OnCreateButt_Pressed;
		LiEd.TextSubmitted += OnLiEd_TextSubmitted;
		LiEd.GuiInput += ev =>
		{
			if (ev.IsActionPressed(InputManager.Names.UICancel, true))
			{
				Canceled?.Invoke();
			}
		};
	}

	public void OnShowing()
	{
		LiEd.CallDeferred(LineEdit.MethodName.GrabFocus);
	}

	#region .Signal Handlers
	
	private void OnCreateButt_Pressed()
	{
		var txt = LiEd.Text;
		if (!txt.IsValidFileName())
		{
			ErrLabel.Text = "Invalid file name";
			GetTree().CreateTimer(2.0).Timeout += () => ErrLabel.Text = string.Empty;
			return;
		}

		SceneManager.MoveToEditingNewLevel(GetTree(), txt);
	}

	private void OnLiEd_TextSubmitted(string _) => OnCreateButt_Pressed();
	
	#endregion .Signal Handlers
}
