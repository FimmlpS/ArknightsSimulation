using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace ArknightsSimulation.Scripts.UI;

/// <summary>Combat backdrop for simulation encounters (Arknights base / warehouse style).</summary>
public partial class SimulationCombatBackground : NCombatBackground
{
    public override void _Ready()
    {
        base._Ready();

        var size = GetViewport().GetVisibleRect().Size;
        if (size.X <= 1 || size.Y <= 1)
        {
            size = new Vector2(1920, 1080);
        }

        Position = Vector2.Zero;
        Size = size;
        GlobalPosition = Vector2.Zero;

        if (GetNodeOrNull("Bg") is TextureRect bg)
        {
            bg.Position = Vector2.Zero;
            bg.Size = size;
        }
        if (GetNodeOrNull("FloorShade") is ColorRect shade)
        {
            shade.Position = new Vector2(0, size.Y * 0.78f);
            shade.Size = new Vector2(size.X, size.Y * 0.22f);
        }
    }
}
