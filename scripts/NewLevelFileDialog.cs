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
		LiEd.CallDeferred(Control.MethodName.GrabFocus);
	}

	#region .Signal Handlers
	
	private void OnCreateButt_Pressed()
	{
		var lvName = LiEd.Text;
		if (IsValidLevelName(lvName))
		{
			if (SaveManager.IsMainLevelRegistered(lvName))
			{
				GiveErrorMessage("Another level has that name");
				return;
			}
			SceneManager.MoveToEditingNewLevel(GetTree(), lvName);
		}
		else
		{
			GiveErrorMessage("Invalid file name");
			return;
		}
	}

	private void OnLiEd_TextSubmitted(string _) => OnCreateButt_Pressed();
	
	#endregion .Signal Handlers


	private bool IsValidLevelName(string lvName)
	{
		return lvName.IsValidFileName();
	}

	private void GiveErrorMessage(string msg)
	{
		ErrLabel.Text = msg;
		GetTree().CreateTimer(2.0).Timeout += () => ErrLabel.Text = string.Empty;
	}
}
