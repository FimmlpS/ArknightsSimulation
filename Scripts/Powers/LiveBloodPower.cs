using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Deadman's Blood. After attacking, the owner loses 10% (15% for the special version) max HP.
/// The special version gains 5% max HP as block; at high ascension both gain 2 Strength.
/// </summary>
public sealed class LiveBloodPower : CustomPowerModel
{
    private bool _special;

    public override LocString Description
    {
        get
        {
            var ascension = AscensionHelper.GetValueIfAscension(
                AscensionLevel.DeadlyEnemies, 1, 0) > 0;
            var suffix = _special
                ? (ascension ? ".specialAscDescription" : ".specialDescription")
                : (ascension ? ".ascDescription" : ".description");
            return new LocString("powers", base.Id.Entry + suffix);
        }
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";

    public void Configure(bool special) => _special = special;

    public override async Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (command.Attacker != Owner || Owner.IsDead || Owner.MaxHp <= 0)
        {
            return;
        }

        Flash();
        var lost = (int)Math.Floor((_special ? 0.15m : 0.1m) * Owner.MaxHp);
        await CreatureCmd.SetCurrentHp(Owner, Math.Max(0, Owner.CurrentHp - lost));
        if (Owner.IsDead)
        {
            return;
        }

        if (_special)
        {
            await CreatureCmd.GainBlock(Owner, (int)(0.05m * Owner.MaxHp), (ValueProp)0, null);
        }

        if (AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 1, 0) > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, 2m, Owner, null);
        }
    }
}
