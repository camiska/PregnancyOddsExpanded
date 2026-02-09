using System;
using StardewModdingAPI;
using StardewValley;

namespace PregnancyOddsExpanded.Integration;


public interface IHaveMoreKidsAPI
{
    void SetPregnancyChanceDelegate(IManifest mod, Func<string, float?> pregnancyChanceDelegate);
    void SetNPCNewChildQuestionDelegate(IManifest mod, Func<NPC, Dialogue?> newChildQuestionDelegate);
    void SetPlayerNewChildQuestionDelegate(IManifest mod, Func<long, string?> newPlayerChildQuestionDelegate);
}