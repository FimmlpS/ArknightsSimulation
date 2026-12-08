using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public static class CressonFormation
{
    public static readonly Vector2[] Cells =
    {
        new(160f, 240f), new(500f, 240f), new(840f, 240f),
        new(160f, 90f), new(500f, 90f), new(840f, 90f),
        new(160f, -60f), new(500f, -60f), new(840f, -60f)
    };

    public const int CenterCell = 4;

    public static void Position(Creature creature, int cell)
    {
        if (cell < 0 || cell >= Cells.Length)
        {
            return;
        }
        var node = NCombatRoom.Instance?.GetCreatureNode(creature);
        if (node != null)
        {
            node.Position = Cells[cell];
        }
    }
}
