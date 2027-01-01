using Godot;
using System;
using System.Reflection.Metadata.Ecma335;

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
		ReqVBox.RemoveAllChildren();
		foreach (var lvid in SaveManager.StatReg.GetAllLevelIds())
		{
			if (CanLevelHaveReqLevel(SelectedLevId, lvid)) // No cycles allowed
			{
				AddElem(lvid);
			}
			else if (lvid != SelectedLevId) // Cyclical dependency
			{
				// TODO: Make it show the level, but not allow adding it and indicate there's a cycle.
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

	private bool CanLevelHaveReqLevel(LevelId currLvId, LevelId reqLvId)
	{
		// TODO: ACTUALLY write an algo that prevents cycles with more than 2 levels...
		return !(currLvId == reqLvId
			|| SaveManager.StatReg.IsReqLevel(currLvId, reqLvId)
			|| SaveManager.StatReg.IsReqLevel(reqLvId, currLvId));
	}
}
