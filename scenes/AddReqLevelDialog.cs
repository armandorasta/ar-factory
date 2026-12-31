using Godot;
using System;

namespace ArFactory;

public partial class AddReqLevelDialog : Godot.Panel
{
	[NodePath("%ReqVBox")] public Godot.VBoxContainer ReqVBox = null!;

	public event Action<LevelId> Selected = null!;

	public LevelId SelectedLevId { get; private set; }

	public override void _Ready()
	{
		this.BindNodesUsingReflection();
	}

	public void OnShowing(LevelId lvid)
	{
		SetLevelId(lvid);
		CatchUpWithChanges();
	}

	public void SetLevelId(LevelId lvid)
	{
		SelectedLevId = lvid;
	}

	private void Elem_Selected(LevelId lvid)
	{
		Selected(lvid);
	}

	private void CatchUpWithChanges()
	{
		foreach (var ch in ReqVBox.GetChildren())
		{
			ReqVBox.RemoveChild(ch);
			ch.QueueFree();
		}

		foreach (var lvid in SaveManager.StatReg.GetAllLevelIds())
		{
			if (lvid != SelectedLevId
				&& !SaveManager.StatReg.IsReqLevel(SelectedLevId, lvid))
			{
				if (SaveManager.StatReg.IsReqLevel(lvid, SelectedLevId)) // No cycles allowed
				{
					// TODO: Make it show the level, but not allow adding it and indicate there's a cycle.
					// TODO: ACTUALLY write an algo that prevents cycles with more than 2 levels...
				}
				else
				{
					AddElem(lvid);
				}
			}
		}
	}

	private void AddElem(LevelId lvid)
	{
		var elem = AddReqLevelDialogElem.Instantiate();
		elem.Selected += Elem_Selected;
		ReqVBox.AddChild(elem);
		elem.SetupAfterReady(lvid);
	}
}
