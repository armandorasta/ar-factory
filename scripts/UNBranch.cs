using System.Text.Json;
using ArFactory.Serialization;
using Godot;

namespace ArFactory;

public sealed partial class UNBranch : Unit
{
	public const UnitTypeId TypeId = UnitTypeId.Branch;
	public static UNBranch Instantiate() => SceneManager.GetUnitScene(TypeId).Instantiate<UNBranch>();


	public CmdIf.CheckType Check { get; private set; }
	public int CmpValue;

	public Tile InTile => m_tlInput!;
	public Tile OutTrueTile => m_tlOutTrue!;
	public Tile OutFalseTile => m_tlOutFalse!;

	private Tile? m_tlInput;
	private Tile? m_tlOutTrue;
	private Tile? m_tlOutFalse;

	public void Setup(WorldPanel world, Vector2I gloc, Direction dir, int workRate, CmdIf.CheckType check, int value)
	{
		BaseInit(world, TickType.OnDemand, workRate, gloc, new Vector2I(1, 2), dir);
		SetCheck(check);
		CmpValue = value;
	}

	protected override void BuildTilesAsIfFacingEast()
	{
		m_tlInput = AddInput(Vector2I.Zero, Direction.West, true);
		m_tlOutTrue  = AddOutput(Vector2I.Zero, Direction.East);
		m_tlOutFalse = AddOutput(new(0, 1), Direction.East);
	}

	public override void PendNewCommands(Simulator.PendProxy pender)
	{
		if (HasPendingCmds())
		{
			PauseThisTick();
			return;
		}

		if (CmdIf.Apply(Check, InTile, CmpValue))
		{
			pender.Pend([
				[ new CmdAwait([InTile]) ],
				[ new CmdSlide(OutTrueTile, Dir) ],
			]);
		}
		else
		{
			pender.Pend([
				[ new CmdAwait([InTile]) ],
				[ new CmdVacate([OutFalseTile]) ],
				[ new CmdTeleport(InTile, OutFalseTile) ],
				[ new CmdSlide(OutFalseTile, Dir) ],
			]);
		}
	}

	public void SetCheck(CmdIf.CheckType newCheck)
	{
		Check = newCheck;
		Modulate = Check switch 
		{
			CmdIf.CheckType.Greater => new(0xAAFFAAFF),
			CmdIf.CheckType.Less => new(0xFFAAAAFF),
			CmdIf.CheckType.Equal or _ => Godot.Colors.White,
		};
	}

	public override JsonElement SerializeToElement() 
	{
		var data = SerializeBase<UNBranchSerializationData>();
		data.Check = Check;
		data.CmpValue = CmpValue;
		return Serializer.SerializeToElement(data);
	}
}
