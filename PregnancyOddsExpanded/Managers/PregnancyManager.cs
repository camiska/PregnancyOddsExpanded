using StardewModdingAPI;
using StardewValley;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded;

internal sealed partial class PregnancyManager : ModManagerBase
{
    private bool _hasFreeLove;
    private bool _hasGenderNeutralityMod;
    private bool _hasHaveMoreKids;
    private bool _hasPlannedParenthood;
    private bool _hasPolyamorySweetLove;
    private bool _hasPregnancyChoice;
    private bool _hasPregnancyOddsBasic;
    private bool _hasSurprisePregnancy;

    private int _plannedParenthoodPartnerDay = int.MinValue;
    private string? _plannedParenthoodPartnerName;
    private bool _plannedParenthoodPartnerCached;

    private bool _isConfirmationQuestion;

    internal PregnancyManager(ModEntry mod)
        : base(mod)
    {
    }

    internal bool HasFreeLove => _hasFreeLove;
    internal bool HasGenderNeutralityMod => _hasGenderNeutralityMod;
    internal bool HasHaveMoreKids => _hasHaveMoreKids;
    internal bool HasPlannedParenthood => _hasPlannedParenthood;
    internal bool HasPolyamorySweetLove => _hasPolyamorySweetLove;
    internal bool HasPregnancyChoice => _hasPregnancyChoice;
    internal bool HasPregnancyOddsBasic => _hasPregnancyOddsBasic;
    internal bool HasSurprisePregnancy => _hasSurprisePregnancy;

    internal bool IsConfirmationQuestion
    {
        get => _isConfirmationQuestion;
        set => _isConfirmationQuestion = value;
    }

    internal bool IsHaveMoreKidsIntegrationActive()
        => _hasHaveMoreKids && Integrations.HaveMoreKidsApi != null;

    internal void ResetPlannedParenthoodCache()
    {
        _plannedParenthoodPartnerDay = int.MinValue;
        _plannedParenthoodPartnerName = null;
        _plannedParenthoodPartnerCached = false;
    }

    internal void DetectInstalledMods()
    {
        _hasPregnancyOddsBasic = Helper.ModRegistry.IsLoaded("camiska.PregnancyOdds");
        _hasPregnancyChoice = Helper.ModRegistry.IsLoaded("Hana.PregnancyChoice");
        _hasGenderNeutralityMod = Helper.ModRegistry.IsLoaded("Hana.GenderNeutralityMod");
        _hasSurprisePregnancy = Helper.ModRegistry.IsLoaded("MiphasGrace.SurpriseBaby1");
        _hasPlannedParenthood = Helper.ModRegistry.IsLoaded("aedenthorn.PlannedParenthood");
        _hasFreeLove = Helper.ModRegistry.IsLoaded("aedenthorn.FreeLove");
        _hasPolyamorySweetLove = Helper.ModRegistry.IsLoaded("ApryllForever.PolyamorySweetLove");
        _hasHaveMoreKids = Helper.ModRegistry.IsLoaded("mushymato.HaveMoreKids");

        if (_hasPregnancyOddsBasic)
            Log.Warn(TR.Get("POE.warning.BasicPregnancyOddsInstalled"));

        if (_hasSurprisePregnancy)
            Log.Warn(TR.Get("POE.warning.surprisePregnancyInstalled"));

        if (_hasHaveMoreKids)
            Log.Trace("HaveMoreKids is installed. PregnancyOdds integration via HMK API");
    }

    internal void RegisterConsoleCommands()
    {
        Helper.ConsoleCommands.Add("camiska.POE_stoptrying",
            StopTryingDescription,
            Command_StopTrying);

        Helper.ConsoleCommands.Add("camiska.POE_starttrying",
            StartTryingDescription,
            Command_StartTrying);

        Helper.ConsoleCommands.Add("camiska.POE_showfertility",
            ShowFertilityDescription,
            Command_ShowFertility);
    }

    internal MultiplayerHostSettings GetHostSettings()
        => Mod.Multiplayer.GetHostSettings();

    internal FarmerPregnancyState GetFarmerStateInternal(Farmer? farmer)
        => Mod.Multiplayer.GetFarmerStateInternal(farmer);

    internal NpcCycleState GetNpcCycleStateInternal(NPC? npc)
        => Mod.Multiplayer.GetNpcCycleStateInternal(npc);

    internal void WriteFarmerStateToModData(Farmer? farmer, FarmerPregnancyState state)
        => Mod.Multiplayer.WriteFarmerStateToModData(farmer, state);

    internal void WriteNpcCycleStateToModData(NPC? npc, NpcCycleState state)
        => Mod.Multiplayer.WriteNpcCycleStateToModData(npc, state);

    internal MultiplayerFarmerOverrides GetFarmerOverrides(Farmer? farmer)
        => Mod.Multiplayer.GetFarmerOverrides(farmer);

    internal ModConfig BuildEffectiveConfig(Farmer? farmer)
        => Mod.Multiplayer.BuildEffectiveConfig(farmer);

    internal void SendFarmhandQuestionOverride(long farmerId, ScheduledQuestion scheduledQuestion, int whichQuestion,
        bool isConfirmation)
        => Mod.Multiplayer.SendFarmhandQuestionOverride(farmerId, scheduledQuestion, whichQuestion, isConfirmation);

    internal void RecordQuestionHistory(Farmer who, string? partnerName, bool isPlayerPlayer,
        bool hadPregnancyChance, int? pregnancyChancePercent, bool wasSuccessful, bool answeredYes)
        => Mod.GameStateQueries.RecordQuestionHistory(who, partnerName, isPlayerPlayer, hadPregnancyChance,
            pregnancyChancePercent, wasSuccessful, answeredYes);

    internal void ScheduleQuestionForTonight(Farmer who, string? partnerName, bool isPlayerPlayer)
        => Mod.GameStateQueries.ScheduleQuestionForTonight(who, partnerName, isPlayerPlayer);
}
