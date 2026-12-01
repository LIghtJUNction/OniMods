using System.Collections.Generic;

namespace OniMcp.Tools
{
    /// <summary>
    /// Shared safety rules for any dig an agent or an automatic helper queues.
    /// A dig is unsafe when it would let a liquid flow into the new opening
    /// (liquid beside or above the cell) or when an unstable solid such as sand
    /// sits directly above the cell and would fall into it.
    /// Cells that are part of the same dig set are not treated as hazards.
    /// </summary>
    internal static class DigSafety
    {
        internal const float LiquidMassThresholdKg = 1f;

        internal static string UnsafeReason(int cell, ICollection<int> digSet)
        {
            if (!Grid.IsValidCell(cell))
                return null;

            int above = Grid.CellAbove(cell);
            if (Grid.IsValidCell(above) && (digSet == null || !digSet.Contains(above)) && Grid.Solid[above])
            {
                var element = Grid.Element[above];
                if (element != null && element.IsUnstable)
                    return "falling_solid_above:" + element.id + "@" + Describe(above);
            }

            foreach (int neighbor in new[] { Grid.CellLeft(cell), Grid.CellRight(cell), above })
            {
                if (!Grid.IsValidCell(neighbor) || (digSet != null && digSet.Contains(neighbor)))
                    continue;
                var element = Grid.Element[neighbor];
                if (element != null && element.IsLiquid && Grid.Mass[neighbor] > LiquidMassThresholdKg)
                    return "liquid_adjacent:" + element.id + "@" + Describe(neighbor);
            }

            return null;
        }

        internal static Dictionary<int, string> UnsafeCells(ICollection<int> cells)
        {
            var set = cells as HashSet<int> ?? new HashSet<int>(cells);
            var result = new Dictionary<int, string>();
            foreach (int cell in set)
            {
                string reason = UnsafeReason(cell, set);
                if (reason != null)
                    result[cell] = reason;
            }
            return result;
        }

        internal static string Describe(int cell)
        {
            Grid.CellToXY(cell, out int x, out int y);
            return "(" + x + "," + y + ")";
        }
    }
}
