using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Display-only marker for Smephi's sleep/revival phase.</summary>
public sealed class SleepPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/dust_release_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/dust_release_84.png";
}
