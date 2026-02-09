using System.Collections.Generic;
using StardewValley;
using StardewValley.Locations;

namespace PregnancyOddsExpanded.Integration;


public interface IFreeLoveAPI
{
    void PlaceSpousesInFarmhouse(FarmHouse farmHouse);
    Dictionary<string, NPC> GetSpouses(Farmer farmer, bool all = true);
    Dictionary<string, NPC> GetSpouses(Farmer farmer, int all);
    void SetLastPregnantSpouse(string name);
}