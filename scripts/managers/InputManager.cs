using Godot;
using System;

namespace ArFactory;

public static class InputManager
{
	public static class Names
	{
		#region .Built-In

		public const string UICancel = "ui_cancel";
		public const string UIUndo = "ui_undo";

		#endregion .Built-In
		#region .User-Defined

		public const string LeftClick = "left_click";
		public const string RightClick = "right_click";
		public const string MidClick = "middle_click";

		// Editor
		public const string EdRotate = "ed_rotate";
		public const string EdDelete = "ed_delete";
		public const string EdSelect = "ed_select";
		public const string EdDeleteSelection = "ed_delete_selection";
		public const string EdIndivSelect = "ed_indiv_select";
		public const string EdCancelSelection = "ed_cancel_selection";
		public const string EdRotationToolNorm = "ed_rotation_tool_norm";
		public const string EdRotationToolAlt = "ed_rotation_tool_alt";
		public const string EdUnitPick = "ed_unit_pick";

		// Camera
		public const string CamUp = "cam_up";
		public const string CamRight = "cam_right";
		public const string CamDown = "cam_down";
		public const string CamLeft = "cam_left";

		#endregion .User-Defined
	}

	public static bool IsAction(Godot.InputEvent ev, string name)
		=> ev.IsAction(name, exactMatch: true);
	public static bool IsActionPressed(Godot.InputEvent ev, string name)
		=> ev.IsActionPressed(name, exactMatch: true);
	public static bool IsActionReleased(Godot.InputEvent ev, string name)
		=> ev.IsActionReleased(name, exactMatch: true);
}
