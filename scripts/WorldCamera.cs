using Godot;
using System;

namespace ArFactory;

public sealed partial class WorldCamera : Godot.Camera2D
{
	public const float DefaultZoom = 0.7f;
	public const MouseButton DragButt = MouseButton.Middle;
	
	public float MoveSpeed = 1000.0f;
	public float ZoomStep = 0.1f;
	public float MinZoom = 0.5f;
	public float MaxZoom = 3.0f;

	private bool m_bMouseLanded = false;
	private Vector2 m_DragOffset = Vector2.Zero;

	private Vector2 m_KeyboardMovementCurrFrameVec = Vector2.Zero;


	public override void _Ready()
	{
		Zoom = DefaultZoom * Vector2.One;
	}

	public override void _Process(double dt)
	{
		Position += m_KeyboardMovementCurrFrameVec / Zoom.X * MoveSpeed * (float)dt;
	
		if (m_bMouseLanded)
		{
			Position = m_DragOffset - GetLocalMousePosition();
		}
	}

	public override void _UnhandledInput(InputEvent ev)
	{
		if (ev is InputEventMouseButton mev && !mev.CtrlPressed && !mev.ShiftPressed)
		{
			if (mev.ButtonIndex == DragButt)
			{
				if (mev.IsPressed())
				{
					m_bMouseLanded = true;
					m_DragOffset = Position + GetLocalMousePosition();
				}
				else if (mev.IsReleased())
				{
					m_bMouseLanded = false;
				}
			}
			else if (mev.ButtonIndex == MouseButton.WheelDown)
			{
				var newZoom = Zoom - ZoomStep * Vector2.One;
				Zoom = newZoom.Clamp(MinZoom, MaxZoom);
			}
			else if (mev.ButtonIndex == MouseButton.WheelUp)
			{
				var newZoom = Zoom + ZoomStep * Vector2.One;
				Zoom = newZoom.Clamp(MinZoom, MaxZoom);
			}
		}

		m_KeyboardMovementCurrFrameVec = Input.GetVector(
			InputManager.Names.CamLeft, 
			InputManager.Names.CamRight, 
			InputManager.Names.CamUp,
			InputManager.Names.CamDown);
	}
}
