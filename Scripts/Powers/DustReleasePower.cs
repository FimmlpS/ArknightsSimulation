using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Smephi gains block and applies Toxic whenever it crosses an HP threshold.</summary>
public sealed class DustReleasePower : CustomPowerModel
{
    private readonly bool[] _triggered = [false, false, false, false];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/dust_release_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/dust_release_84.png";

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || Owner.MaxHp <= 0)
        {
            return;
        }

        var ratio = Owner.CurrentHp * 100 / Owner.MaxHp;
        var thresholds = new[] { 80, 60, 40, 20 };
        for (var i = 0; i < thresholds.Length; i++)
        {
            if (_triggered[i] || ratio > thresholds[i])
            {
                continue;
            }
            _triggered[i] = true;
            await CreatureCmd.GainBlock(Owner, 20m, (ValueProp)0, null);
            foreach (var player in Owner.CombatState!.Players)
            {
                await PowerCmd.Apply<ToxicPower>(choiceContext, player.Creature, 2m, Owner, null);
            }
        }
    }
}
