using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace ArFactory;

using Vector2I = Godot.Vector2I;
using Vector2 = Godot.Vector2;
using GD = Godot.GD;

public class UndoManager(LevelEditor parentEditor)
{
	private LevelEditor Ed { get; } = parentEditor;
	private readonly Stack<List<EditorOperation>> m_OpStack = [];

#if DEBUG
	private bool m_bCalledBegin = false;
#endif // DEBUG

	public bool IsEmpty() => m_OpStack.Count == 0;

	public void BeginNewGroup()
	{
		MakeSureCalledBeginIs(false);
#if DEBUG
		m_bCalledBegin = true;
#endif // DEBUG

		// If the last group is empty, just use that...
		if (m_OpStack.TryPeek(out var opGroup) && opGroup.Count == 0)
		{
			return;
		}

		m_OpStack.Push([]);
	}

	public void EndGroup()
	{
		MakeSureCalledBeginIs(true);
#if DEBUG
		m_bCalledBegin = false; /// Must be reset before calling <see cref="PopLast"/>!
#endif // DEBUG

		if (m_OpStack.Peek().Count == 0)
		{
			PopLast();
		}
	}

	public void PushToLast(EditorOperation newOp) => PushToLast([newOp]);
	public void PushToLast(IEnumerable<EditorOperation> newOp)
	{
		Debug.Assert(!IsEmpty());
		MakeSureCalledBeginIs(true);
		m_OpStack.Peek().AddRange([.. newOp]);
	}

	/// <summary>
	/// Executes the passed operation only, not the whole group.
	/// </summary>
	public void PushToLastExec(EditorOperation newOp) => PushToLastExec([newOp]);

	/// <summary>
	/// Executes the passed operations only, not the whole group.
	/// </summary>
	public void PushToLastExec(IEnumerable<EditorOperation> newGroup)
	{
		PushToLast(newGroup);
		Ed.SetVerified(false);
		foreach (var op in newGroup)
		{
			op.Do(Ed);
		}
	}

	public void PopLast()
	{
		Debug.Assert(!IsEmpty());
		MakeSureCalledBeginIs(false);
		_ = m_OpStack.Pop();
	}

	public void PopLastUndo()
	{
		UndoLast();
		PopLast();
	}

	/// <summary>
	/// Executes last group in the order they were placed.
	/// </summary>
	public void ExecLast()
	{
		Debug.Assert(!IsEmpty());
		Ed.SetVerified(false);
		foreach (var op in m_OpStack.Peek())
		{
			op.Do(Ed);
		}
	}

	/// <summary>
	/// Undoes last group in the reverse order.
	/// </summary>
	public void UndoLast()
	{
		Debug.Assert(!IsEmpty());
		Ed.SetVerified(false);
		var opGroup = m_OpStack.Peek();
		for (var i = opGroup.Count; i > 0; --i)
		{
			opGroup[i - 1].Undo(Ed);
		}
	}

	[Conditional("DEBUG")]
	private void MakeSureCalledBeginIs(bool what)
	{
#if DEBUG
		Debug.Assert(m_bCalledBegin == what);
#endif // DEBUG
	}
}

public abstract class EditorOperation()
{
	/// <summary>
	/// Called once and before <see cref="Undo"/>.
	/// </summary>
	public abstract void Do(LevelEditor editor);

	/// <summary>
	/// The operation is discarded after one call of this after <see cref="Do"/>.
	/// </summary>
	public abstract void Undo(LevelEditor editor);
}

/// <summary>
/// Places and deletes a unit on a specific location, saving info when the unit is deleted so it can reconstruct it.
/// </summary>
public class EOUnitPlacement(UnitTypeId utid, Vector2I gloc, Direction dir, LevelEditor.UnitRestriction r) : EditorOperation
{
	public Vector2I GL = gloc;
	public UnitTypeId UTId = utid;
	public Direction Dir = dir;
	public LevelEditor.UnitRestriction Restrictions = r;

	public override void Do(LevelEditor editor)
	{
		Debug.Assert(UTId is not UnitTypeId.Invalid); // Make sure it's not called twice in a row.
		var info = LevelEditor.GetUnitInfoForEditor(UTId);
		Debug.Assert(Unit.CanFitIn(editor.World, GL, info.Dims, Dir));
		var u = info.PlacementFunc.Invoke(editor.UniMan, GL, Dir);
		editor.SetUnitRestrictions(u, Restrictions);
		UTId = UnitTypeId.Invalid;
	}

	public override void Undo(LevelEditor editor)
	{
		Debug.Assert(UTId is UnitTypeId.Invalid); // Make sure it's not called twice in a row.
		var tgtUnit = Debug.AsNonNull(editor.UniMan.GetUnit(GL));

		Restrictions = editor.GetUnitRestrictions(tgtUnit);
		UTId = UnitManager.TypeIdOf(tgtUnit);
		Dir = tgtUnit.Dir;

		editor.RemoveAllRestrictionsFromUnit(tgtUnit);
		editor.UniMan.DeleteUnit(tgtUnit);
	}
}

/// <summary>
/// Exact oppsite of <see cref="EOUnitPlacement"/>.
/// </summary>
public class EOUnitDeletion(Vector2I gloc) : EditorOperation
{
	private readonly EOUnitPlacement m_Placement = new(UnitTypeId.Invalid, gloc, Direction.East, new());
	public override void Do(LevelEditor editor) => m_Placement.Undo(editor);
	public override void Undo(LevelEditor editor) => m_Placement.Do(editor);
}

/// <summary>
/// Moves a unit from a tile to another, or to the same tile it's in.
/// </summary>
public class EOUnitMove(IEnumerable<(Vector2I, Vector2I)> glPairs) : EditorOperation
{
	private readonly (Vector2I SrcGL, Vector2I DestGL)[] m_Pairs = [.. glPairs];

	public override void Do(LevelEditor editor)
	{
		var allUnits = new List<Unit>();
		foreach (var (srcgloc, _) in m_Pairs)
		{
			var u = Debug.AsNonNull(editor.UniMan.GetUnit(srcgloc));
			u.Deconstruct();
			allUnits.Add(u);
		}

		foreach (var ((_, destgloc), u) in m_Pairs.Zip(allUnits))
		{
			u.SetGLocation(destgloc);
			u.Construct();
		}
	}

	public override void Undo(LevelEditor editor)
	{
		var allUnits = new List<Unit>();
		foreach (var (_, destgloc) in m_Pairs)
		{
			var u = Debug.AsNonNull(editor.UniMan.GetUnit(destgloc));
			u.Deconstruct();
			allUnits.Add(u);
		}

		foreach (var ((srcgloc, _), u) in m_Pairs.Zip(allUnits))
		{
			u.SetGLocation(srcgloc);
			u.Construct();
		}
	}
}

/// <summary>
/// Just calls <see cref="Unit.SetDirection"/> accordingly.
/// </summary>
public class EOUnitSetDirection(Vector2I gloc, Direction toDir) : EditorOperation
{
	public Vector2I GL = gloc;
	public Direction SrcDir;
	public Direction DestDir = toDir;

	public override void Do(LevelEditor editor)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		// Doesn't work since the unit itself is always gonna be in the way
		// Debug.Assert(Unit.CanFitIn(editor.World, GL, tgtUnit.Dimensions, DestDir));
		SrcDir = tgtUnit.Dir;
		tgtUnit.SetDirection(DestDir);
	}

	public override void Undo(LevelEditor editor)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		// Doesn't work since the unit itself is always gonna be in the way
		// Debug.Assert(Unit.CanFitIn(editor.World, GL, tgtUnit.Dimensions, SrcDir));
		tgtUnit.SetDirection(SrcDir);
	}
}
