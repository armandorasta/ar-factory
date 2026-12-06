using Godot;
using System;

namespace ArFactory;

public partial class UnitPickerButt : Godot.Button
{
	public delegate Unit UnitPlacementFunc(UnitManager uniMan, Vector2I gloc, Direction dir);

	public static readonly ButtonGroup ButtGroup = new();

	public static UnitPickerButt Instantiate()
		=> SceneManager.UnitPickerButtScene.Instantiate<UnitPickerButt>();

	public Type UnitType { get; private set; } = null!;
	
	private UnitPlacementFunc PlacementFunc { get; set; } = null!;

	public void SetupAfterReady(Type tu, string label, UnitPlacementFunc func)
	{
		Text = label;
		CustomMinimumSize = new Vector2I(0, 90);
		ButtonGroup = UnitPickerButt.ButtGroup;
		ToggleMode = true;
		SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		Icon = UnitManager.GetUnitTex(tu);
		IconAlignment = HorizontalAlignment.Center;
		VerticalIconAlignment = VerticalAlignment.Top;
		ExpandIcon = true;
		AddThemeFontSizeOverride("font_size", 10);

		UnitType = tu;
		PlacementFunc = func;
	}

	public void OverridePlacementFunc(UnitPlacementFunc newFunc)
	{
		PlacementFunc = newFunc;
	}

	public Unit Place(UnitManager uniMan, Vector2I gloc, Direction dir) 
		=> PlacementFunc.Invoke(uniMan, gloc, dir);
}
