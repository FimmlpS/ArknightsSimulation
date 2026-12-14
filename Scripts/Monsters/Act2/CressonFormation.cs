using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Combat;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public static class CressonFormation
{
    // Rows are 220px apart (was 150px) so the lower row's Spine/intent does
    // not cover the upper row's health bar and intent UI.
    public static readonly Vector2[] Cells =
    {
        new(160f, 250f), new(500f, 250f), new(840f, 250f),
        new(160f, 30f), new(500f, 30f), new(840f, 30f),
        new(160f, -190f), new(500f, -190f), new(840f, -190f)
    };

    public const int CenterCell = 4;
    /// <summary>Initial nursery cell: middle-right (Cresson starts center).</summary>
    public const int NurseryStartCell = 5;

    public static string SlotName(int cell) => "cell" + cell;

    /// <summary>
    /// Draw Cresson above all summoned nurseries (same z; later siblings draw on
    /// top). The nursery only shows a buff intent, so covering its UI is fine.
    /// </summary>
    public static void BringToFront(Creature creature)
    {
        var node = NCombatRoom.Instance?.GetCreatureNode(creature);
        var parent = node?.GetParent();
        if (node != null && parent != null)
        {
            parent.MoveChild(node, parent.GetChildCount() - 1);
        }
    }

    public static void BringBossToFront(ICombatState? combatState)
    {
        var cresson = combatState?.Enemies.FirstOrDefault(e => e.Monster is Cresson);
        if (cresson != null)
        {
            BringToFront(cresson);
        }
    }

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
