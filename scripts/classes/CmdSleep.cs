namespace ArFactory;

/// <summary>
/// Does nothing for a specified number of ticks, useful for testing.
/// </summary>
public sealed class CmdSleep : Command
{
	public CmdSleep(int tickCount) : base(tickCount, true)
	{
		Debug.Assert(tickCount > 0);
	}

	protected override void OnTick(Simulator.OnTickMediator ticker) { }
	protected override void OnEdge(Simulator.OnEdgeMediator ticker) { }


	public override string ToString() => Utilz.ReplaceBaseNameInToString(base.ToString(), "Sleep");
}
