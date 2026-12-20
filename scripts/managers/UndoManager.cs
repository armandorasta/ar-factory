using System;
using System.Collections.Generic;
using System.Diagnostics;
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
		m_Editor.SetVerified(false);
		foreach (var op in newGroup)
		{
			op.Do(m_Editor);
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
		m_Editor.SetVerified(false);
		foreach (var op in m_OpStack.Peek())
		{
			op.Do(m_Editor);
		}
	}

	/// <summary>
	/// Undoes last group in the reverse order.
	/// </summary>
	public void UndoLast()
	{
		Debug.Assert(!IsEmpty());
		m_Editor.SetVerified(false);
		var opGroup = m_OpStack.Peek();
		for (var i = opGroup.Count; i > 0; --i)
		{
			opGroup[i - 1].Undo(m_Editor);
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
	public abstract void Do(Editor editor);

	/// <summary>
	/// The operation is discarded after one call of this after <see cref="Do"/>.
	/// </summary>
	public abstract void Undo(Editor editor);
}

public class EOUnitPlacement(UnitTypeId utid, Vector2I gloc, Direction dir, bool bFreeze) : EditorOperation
{
	public Vector2I GL = gloc;
	public UnitTypeId UTId = utid;
	public Direction Dir = dir;
	public bool FreezeFlag = bFreeze;

	public override void Do(Editor editor)
	{
		var editInfo = Editor.GetUnitInfoForEditor(UTId);
		Debug.Assert(Unit.CanFitIn(editor.World, GL, editInfo.Dims, Dir));
		var u = editInfo.PlacementFunc.Invoke(editor.UniMan, GL, Dir);
		if (FreezeFlag) { editor.FreezeUnit(u); }
	}

	public override void Undo(Editor editor)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		if (editor.IsUnitFrozen(tgtUnit)) { editor.UnfreezeUnit(tgtUnit); }
		editor.UniMan.DeleteUnit(tgtUnit);
	}
}

/// <summary>
/// The <paramref name="bForce"/> flag is required to delete frozen units; only in debug mode tho.
/// </summary>
public class EOUnitDeletion(Vector2I gloc, bool bForce = false) : EditorOperation
{
	public Vector2I GL = gloc;
	public UnitTypeId UTId = UnitTypeId.Invalid;
	public Direction Dir;
	public bool FreezeFlag = bForce; // Acts like bForce in Do.

	public override void Do(Editor editor)
	{
		Debug.Assert(UTId is UnitTypeId.Invalid); // Make sure it's not called twice in a row.
		var tgtUnit = Debug.AsNonNull(editor.UniMan.GetUnit(GL));
		if (editor.IsUnitFrozen(tgtUnit))
		{
			Debug.Assert(FreezeFlag, $"Deleting frozen units requires passing the {nameof(bForce)} flag!");
			editor.UnfreezeUnit(tgtUnit);
		}
		else
		{
			FreezeFlag = false;
		}

		editor.UniMan.DeleteUnit(tgtUnit);
		UTId = UnitManager.TypeIdOf(tgtUnit);
		Dir = tgtUnit.Dir;
	}

	public override void Undo(Editor editor)
	{
		Debug.Assert(UTId is not UnitTypeId.Invalid); // Make sure it's not called twice in a row.
		var info = Editor.GetUnitInfoForEditor(UTId);
		Debug.Assert(Unit.CanFitIn(editor.World, GL, info.Dims, Dir));
		var u = info.PlacementFunc.Invoke(editor.UniMan, GL, Dir);
		if (FreezeFlag) { editor.FreezeUnit(u); }
		UTId = UnitTypeId.Invalid;
	}
}

/// <summary>
/// Moves a unit from a tile to another, or to the same tile it's in.
/// </summary>
public class EOUnitMove(IEnumerable<(Vector2I, Vector2I)> glPairs) : EditorOperation
{
	private readonly (Vector2I SrcGL, Vector2I DestGL)[] m_Pairs = [.. glPairs];

	public override void Do(Editor editor)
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

	public override void Undo(Editor editor)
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

	public override void Do(Editor editor)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		// Doesn't work since the unit itself is always gonna be in the way
		// Debug.Assert(Unit.CanFitIn(editor.World, GL, tgtUnit.Dimensions, DestDir));
		SrcDir = tgtUnit.Dir;
		tgtUnit.SetDirection(DestDir);
	}

	public override void Undo(Editor editor)
	{
		var tgtUnit = editor.UniMan.GetUnit(GL);
		Debug.Assert(tgtUnit is not null);
		// Doesn't work since the unit itself is always gonna be in the way
		// Debug.Assert(Unit.CanFitIn(editor.World, GL, tgtUnit.Dimensions, SrcDir));
		tgtUnit.SetDirection(SrcDir);
	}
}
