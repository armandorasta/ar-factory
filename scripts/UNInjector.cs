using System.Collections.Generic;

namespace ArFactory;

public sealed partial class UNInjector : Unit
{
	private readonly List<List<Command>> m_CmdSequenceNextTick = [];

	public void Setup(WorldPanel world)
	{
		InjectorBaseInit(world, 1);
	}

	protected override void BuildTilesAsIfFacingEast() { }
	
	public override void PendNewCommands(Simulator.PendProxy pender)
	{
		pender.Pend(m_CmdSequenceNextTick);
		m_CmdSequenceNextTick.Clear();
	}

	// Breaks everything if called after OnTick and before OnEdge...
	public void PendParallel(IEnumerable<Command> cmds, int index = 0)
	{
		Debug.Assert(0 <= index && index <= m_CmdSequenceNextTick.Count);
		if (index < m_CmdSequenceNextTick.Count)
		{
			m_CmdSequenceNextTick[index].AddRange(cmds);
		}
		else
		{
			m_CmdSequenceNextTick.Add([.. cmds]);
		}
	}

	public void PendFullSequence(IEnumerable<IEnumerable<Command>> seq, int startIndex = 0)
	{
		Debug.Assert(0 <= startIndex && startIndex <= m_CmdSequenceNextTick.Count);
		var i = 0;
		foreach (var group in seq)
		{
			PendParallel(group, i);
			++i;
		}
	}

	public override string ToString() 
		=> Utilz.ReplaceBaseNameInToString(base.ToString(), "Injector");

	public override void Construct() { }
	public override void Deconstruct() { }
}
