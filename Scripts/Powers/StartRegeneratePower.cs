using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Heals Amount at the start of the owner's turn. Does not decay.</summary>
public sealed class StartRegeneratePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";

    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Enemy && participants.Contains(Owner) && !Owner.IsDead)
        {
            Flash();
            await CreatureCmd.Heal(Owner, Amount);
        }
    }
}
