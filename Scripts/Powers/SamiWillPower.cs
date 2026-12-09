using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace ArknightsSimulation.Scripts.Powers;

public sealed class SamiWillPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath =>
        "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath =>
        "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";
}
