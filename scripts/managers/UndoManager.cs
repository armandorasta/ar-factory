using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ArFactory;
using Vector2I = Godot.Vector2I;
using Vector2 = Godot.Vector2;
using GD = Godot.GD;

public class UndoManager(Editor parentEditor)
{
	private readonly Editor m_Editor = parentEditor;
	private readonly Stack<List<EditorOperation>> m_OpStack = [];

	public bool IsEmpty() => m_OpStack.Count == 0;
	public void BeginNewGroup()
	{
		// If the last group is empty, just use that...
		if (m_OpStack.TryPeek(out var opGroup) && opGroup.Count == 0)
		{
			return;
		}
		
		m_OpStack.Push([]);
	}

	public void PushToLast(EditorOperation newOp) => PushToLast([newOp]);
	public void PushToLast(IEnumerable<EditorOperation> newOp)
	{
		if (m_OpStack.TryPeek(out var opGroup))
		{
			opGroup.AddRange([.. newOp]);
		}
		else Debug.Assert(false);
	}

	public void PushToLastGroupExec(EditorOperation newOp) => PushToLastGroupExec([newOp]);
	public void PushToLastGroupExec(IEnumerable<EditorOperation> newGroup)
	{
		PushToLast(newGroup);
		foreach (var op in newGroup) 
		{
			op.Do(m_Editor);
		}
	}

	public void PushNewGroup(IEnumerable<EditorOperation> newOp)
	{
		BeginNewGroup();
		PushToLast(newOp);
	}

	public void PushNewGroupExec(IEnumerable<EditorOperation> newGroup)
	{
		PushNewGroup(newGroup);
		ExecuteLastGroup();
	}

	public void ExecuteLastGroup()
	{
		if (m_OpStack.TryPeek(out var opGroup))
		{
			foreach (var op in opGroup) 
			{
				op.Do(m_Editor);
			}
		}
		else Debug.Assert(false);
	}
	
	public void Undo()
	{
		if (m_OpStack.TryPop(out var opGroup))
		{
			foreach (var op in opGroup) 
			{
				op.Undo(m_Editor);
			}
		}
	}
}

public abstract class EditorOperation()
{
	/// <summary>
	/// Called once and before <see cref="Undo"/>.
	/// </summary>
	public abstract void Do(Editor editor);

	/// <summary>
	/// The operation is discarded after one call of this after <see cref="Do"/>.
	/// </summary>
	public abstract void Undo(Editor editor);
}

public class EOUnitPlacement(UnitTypeId utid, Vector2I gloc, Direction dir) : EditorOperation
{
	public Vector2I GL = gloc;
	public UnitTypeId UTId = utid;
	public Direction Dir = dir;

	public override void Do(Editor editor)
	{
		var editInfo = Editor.GetUnitInfoForEditor(UTId);
		Debug.Assert(Unit.CanFitIn(editor.World, GL, editInfo.Dims, Dir));
		editInfo.PlacementFunc.Invoke(editor.UniMan, GL, Dir);
	}

	public override void Undo(Editor editor)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		editor.UniMan.DeleteUnit(tgtUnit!);
	}
}

public class EOUnitDeletion(Vector2I gloc) : EditorOperation
{
	public Vector2I GL = gloc;
	public UnitTypeId UTId = UnitTypeId.Invalid;
	public Direction Dir;

	public override void Do(Editor editor)
	{
		Debug.Assert(UTId is UnitTypeId.Invalid); // Must be called no more than once
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);

		editor.UniMan.DeleteUnit(tgtUnit!);
		UTId = UnitManager.TypeIdOf(tgtUnit!);
		Dir = tgtUnit!.Dir;
	}

	public override void Undo(Editor editor)
	{
		Debug.Assert(UTId is not UnitTypeId.Invalid); // Must be AFTER `Do`.
		var info = Editor.GetUnitInfoForEditor(UTId);
		Debug.Assert(Unit.CanFitIn(editor.World, GL, info.Dims, Dir));
		info.PlacementFunc.Invoke(editor.UniMan, GL, Dir);
		UTId = UnitTypeId.Invalid;
	}
}

/// <summary>
/// Moves a unit from a tile to another, or to the same tile it's in.
/// </summary>
public class EOUnitMove(Rect2I rect, Vector2I offset) : EditorOperation
{
	public static EOUnitMove MakeSingle(Vector2I gfrom, Vector2I gto)
	{
		return new(new Rect2I(gfrom, Vector2I.One), gto - gfrom);
	}

	public Rect2I Rect = rect;
	public Vector2I Offset = offset;

	public override void Do(Editor editor) => Move(editor, Rect.Position, Offset);
	public override void Undo(Editor editor) => Move(editor, Rect.Position + Offset, -Offset);

	private void Move(Editor editor, Vector2I from, Vector2I offset)
	{
		var allUnits = new List<Unit>();
		for (var y = from.Y; y < from.Y + Rect.Size.Y; ++y)
		{
			for (var x = from.X; x < from.X + Rect.Size.X; ++x)
			{
				if (editor.UniMan.GetUnit(new Vector2I(x, y)) is { } tgtUnit)
				{
					tgtUnit.Deconstruct();
					allUnits.Add(tgtUnit);
				}
			}
		}

		foreach (var u in allUnits)
		{
			u.SetGLocation(u.GLocation + offset);
			u.Construct();
		}
	}
}

public class EOUnitRotation(Vector2I gloc, Direction fromDir, Direction toDir) : EditorOperation
{
	public Vector2I GL = gloc;
	public Direction SrcDir = fromDir;
	public Direction DestDir = toDir;

	public override void Do(Editor editor) => Rotate(editor, SrcDir, DestDir);
	public override void Undo(Editor editor) => Rotate(editor, DestDir, SrcDir);

	private void Rotate(Editor editor, Direction from, Direction to)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		// Debug.Assert(Unit.CanFitIn(editor.World, GL, tgtUnit!.Dimensions, to));
		tgtUnit!.SetDirection(to);
	}
}
