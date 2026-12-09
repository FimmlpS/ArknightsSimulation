using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Dust Release. Every 20% of max HP lost grants block and an independent Toxic.
/// The revived (stronger) version grants stronger Toxics.
/// </summary>
public sealed class DustReleasePower : CustomPowerModel
{
    private static readonly float[] Thresholds = { 0.8f, 0.6f, 0.4f, 0.2f, 0f };
    private readonly bool[] _triggered = new bool[Thresholds.Length];
    private bool _initialized;

    public bool Stronger { get; private set; }

    public override LocString Description
    {
        get
        {
            var ascension = AscensionHelper.GetValueIfAscension(
                AscensionLevel.DeadlyEnemies, 1, 0) > 0;
            var suffix = Stronger
                ? (ascension ? ".strongAscDescription" : ".strongDescription")
                : (ascension ? ".ascDescription" : ".description");
            return new LocString("powers", base.Id.Entry + suffix);
        }
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/dust_release_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/dust_release_84.png";

    public void Configure(bool stronger)
    {
        if (stronger)
        {
            Stronger = true;
        }
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (!_initialized)
        {
            _initialized = true;
            var ratio = Owner.MaxHp <= 0 ? 0f : (float)Owner.CurrentHp / Owner.MaxHp;
            for (var i = 0; i < Thresholds.Length; i++)
            {
                _triggered[i] = ratio <= Thresholds[i];
            }
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || Owner.IsDead || Owner.MaxHp <= 0)
        {
            return;
        }

        var ratio = (float)Owner.CurrentHp / Owner.MaxHp;
        var triggered = false;
        for (var i = 0; i < Thresholds.Length; i++)
        {
            if (_triggered[i] || ratio > Thresholds[i])
            {
                continue;
            }

            _triggered[i] = true;
            triggered = true;
            var block = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 30, 20);
            await CreatureCmd.GainBlock(Owner, block, (ValueProp)0, null);
            await ApplyToxic(choiceContext);
        }

        if (triggered)
        {
            Flash();
        }
    }

    private async Task ApplyToxic(PlayerChoiceContext choiceContext)
    {
        var duration = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 3, 2);
        var toxic = await PowerCmd.Apply<ToxicPower>(
            choiceContext, Owner, duration, Owner, null);
        toxic?.Configure(Stronger, justApplied: false);
    }
}
