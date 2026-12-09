using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace ArknightsSimulation.Scripts.Powers;

public sealed class WoodCrackThresholdPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath =>
        "res://ArknightsSimulation/images/powers/self_collapse_32.png";
    public override string? CustomBigIconPath =>
        "res://ArknightsSimulation/images/powers/self_collapse_84.png";
}
