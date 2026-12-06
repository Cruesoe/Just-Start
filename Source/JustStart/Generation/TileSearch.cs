using System;
using RimWorld.Planet;

namespace JustStart
{
    public sealed class TileSearch
    {
        public PlanetTile Tile = PlanetTile.Invalid;

        /// <summary>Tiles that could otherwise be settled, counted by the first setting each failed.</summary>
        public readonly int[] RuledOut = new int[Enum.GetValues(typeof(SiteFilter)).Length];

        public bool Found => Tile.Valid;
    }
}
