using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Cards.Status;
using MegaCrit.Sts2.Core.Models.Powers;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Guiding Evolution. 80% of damage dealt to Dsbish's allies is redirected to Dsbish.
/// When its hardened shell reaches zero, every player gains a Cage of Person and this effect
/// turns off until the next enemy turn.
/// </summary>
public sealed class DetectPower : CustomPowerModel
{
    private bool _enabled = true;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/detect_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/detect_84.png";

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Enemy)
        {
            _enabled = true;
        }
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (!_enabled || target == null || target == Owner || Owner.IsDead
            || target.Side != Owner.Side || Owner.CombatState == null)
        {
            return 1m;
        }
        return 0.2m;
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (Owner.IsDead || Owner.CombatState == null)
        {
            return;
        }

        if (target == Owner)
        {
            await CheckShell(choiceContext);
            return;
        }

        if (!_enabled || target.Side != Owner.Side || result.TotalDamage <= 0)
        {
            return;
        }

        // The ally only takes 20%, so the damage it just received equals 20% of the original hit.
        // The remaining 80% is dealt to Dsbish as unblockable, unpowered damage.
        var transfer = (int)Math.Floor(result.TotalDamage * 4m);
        if (transfer > 0)
        {
            Flash();
            await CreatureCmd.Damage(choiceContext, Owner, transfer,
                ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
            await CheckShell(choiceContext);
        }
    }

    private async Task CheckShell(PlayerChoiceContext choiceContext)
    {
        if (!_enabled || Owner.CombatState == null)
        {
            return;
        }

        var shell = Owner.GetPower<HardenedShellPower>();
        if (shell == null || shell.Amount > 0)
        {
            return;
        }

        _enabled = false;
        Flash();
        foreach (var player in Owner.CombatState.Players)
        {
            await CardPileCmd.AddToCombatAndPreview<CageOfPersonCard>(
                player.Creature, PileType.Hand, 1, null);
        }
    }
}
