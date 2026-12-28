using Godot;
using System;

namespace ArFactory;

public partial class UnitPickerButt : Godot.Button
{
	public delegate Unit UnitPlacementFunc(UnitManager uniMan, Vector2I gloc, Direction dir);

	public static readonly ButtonGroup ButtGroup = new();

	public static UnitPickerButt Instantiate()
		=> SceneManager.UnitPickerButtScene.Instantiate<UnitPickerButt>();

	public UnitTypeId UTId;

	private UnitPlacementFunc PlacementFunc { get; set; } = null!;

	public void SetupAfterReady(UnitTypeId utid, string label, UnitPlacementFunc func)
	{
		Debug.Assert(GetParent() is not null);
		Text = label;
		CustomMinimumSize = new Vector2I(0, 90);
		ButtonGroup = UnitPickerButt.ButtGroup;
		ToggleMode = true;
		SizeFlagsHorizontal = Godot.Control.SizeFlags.ExpandFill;
		Icon = UnitManager.GetUnitTex(utid);
		IconAlignment = HorizontalAlignment.Center;
		VerticalIconAlignment = VerticalAlignment.Top;
		ExpandIcon = true;
		AddThemeFontSizeOverride("font_size", 10);

		UTId = utid;
		PlacementFunc = func;
	}

	public void OverridePlacementFunc(UnitPlacementFunc newFunc)
	{
		PlacementFunc = newFunc;
	}

	public Unit Place(UnitManager uniMan, Vector2I gloc, Direction dir)
		=> PlacementFunc(uniMan, gloc, dir);
}
