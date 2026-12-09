using System;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Toxic. Whenever a player gains block, they lose block and Smephi's next attack deals more
/// damage. Each application is an independent timed stack, approximated by Amount / 2.
/// </summary>
public sealed class ToxicPower : CustomPowerModel
{
    private int _damageIncrease;
    private bool _skipTick;

    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public bool Stronger { get; private set; }

    public override LocString Description
    {
        get
        {
            var suffix = Stronger ? ".strongDescription" : ".description";
            return new LocString("powers", base.Id.Entry + suffix);
        }
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/toxic_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/toxic_84.png";

    public void Configure(bool stronger, bool justApplied)
    {
        Stronger |= stronger;
        _skipTick = justApplied;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer == Owner && target?.Side == CombatSide.Player && _damageIncrease > 0)
        {
            // Additive hooks return a delta; only add Toxic's accumulated bonus.
            return _damageIncrease;
        }
        return 0m;
    }

    public override async Task AfterBlockGained(Creature creature, decimal amount, ValueProp props,
        CardModel? cardSource)
    {
        if (Owner.IsDead || Owner.CombatState == null || creature.Side != CombatSide.Player
            || !Owner.CombatState.Players.Any(p => p.Creature == creature))
        {
            return;
        }

        Flash();
        _damageIncrease++;
        await CreatureCmd.LoseBlock(new ThrowingPlayerChoiceContext(), creature,
            Stronger ? 2 : 1, Owner);
    }

    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (command.Attacker == Owner)
        {
            _damageIncrease = 0;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        System.Collections.Generic.IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || !participants.Contains(Owner))
        {
            return;
        }

        if (_skipTick)
        {
            _skipTick = false;
            return;
        }

        await PowerCmd.Decrement(this);
    }
}
