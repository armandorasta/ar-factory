using Godot;
using System;

namespace ArFactory;

public record struct LevelId
{
	public static readonly LevelId Invalid = default;
	public static readonly int MinValue = 100;
	public static readonly int MaxValue = int.MaxValue;

	public static bool IsValidValue(int val) => val >= MinValue;

	public int Value
	{
		readonly get => m_Value;
		set
		{
			Debug.Assert(IsValidValue(value));
			m_Value = value;
		}
	}

	private int m_Value;

	public LevelId(int val)
	{
		m_Value = val;
	}

	public override readonly string ToString() => m_Value.ToString();
}
