using System.Collections.Generic;
using StardewValley;
using StardewValley.Locations;


namespace PregnancyOddsExpanded.Integration;


public interface IPolyamorySweetLoveAPI
{
    Dictionary<string, NPC> GetSpouses(Farmer farmer, bool all = false);
    void SetLastPregnantSpouse(string name);
}
