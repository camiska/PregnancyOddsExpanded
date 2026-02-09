using System;
using StardewModdingAPI;
using StardewValley;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded;

internal sealed partial class MultiplayerManager : ModManagerBase
{
    private const int MpConfigSyncDebounceTicks = 60;
    private bool _pendingMpConfigSync;
    private int _mpConfigSyncTicksRemaining;
    private bool _wasPoeGmcmMenuOpen;
    private string? _lastMpConfigSyncFingerprint;

    internal MultiplayerManager(ModEntry mod)
        : base(mod)
    {
    }

    internal void RequestMpConfigSyncDebounced()
    {
        if (!Context.IsWorldReady || Game1.player == null)
            return;

        if (!Context.IsMultiplayer)
            return;

        _pendingMpConfigSync = true;
        _mpConfigSyncTicksRemaining = MpConfigSyncDebounceTicks;
    }

    internal void ProcessPendingMpConfigSync(bool isPoeGmcmMenuOpen)
    {
        if (!Context.IsWorldReady || Game1.player == null || !Context.IsMultiplayer)
        {
            _pendingMpConfigSync = false;
            _mpConfigSyncTicksRemaining = 0;
            _wasPoeGmcmMenuOpen = isPoeGmcmMenuOpen;
            return;
        }

        bool gmcmJustClosed = _wasPoeGmcmMenuOpen && !isPoeGmcmMenuOpen;
        _wasPoeGmcmMenuOpen = isPoeGmcmMenuOpen;

        if (gmcmJustClosed)
        {
            FlushPendingMpConfigSync(force: false);
            return;
        }

        if (!_pendingMpConfigSync)
            return;

        if (_mpConfigSyncTicksRemaining > 0)
            _mpConfigSyncTicksRemaining--;

        if (_mpConfigSyncTicksRemaining <= 0)
            FlushPendingMpConfigSync(force: false);
    }

    internal void ResetForTitle()
    {
        ClearMultiplayerState();
        _globalState = null;
        _pendingMpConfigSync = false;
        _mpConfigSyncTicksRemaining = 0;
        _wasPoeGmcmMenuOpen = false;
        _lastMpConfigSyncFingerprint = null;
        _lastMissingHostSettingsLogDay = int.MinValue;
    }

    private void FlushPendingMpConfigSync(bool force)
    {
        if (!_pendingMpConfigSync)
            return;

        _pendingMpConfigSync = false;
        _mpConfigSyncTicksRemaining = 0;

        string fingerprint = GetMpConfigSyncFingerprint();
        if (!force && fingerprint == _lastMpConfigSyncFingerprint)
            return;

        try
        {
            OnMultiplayerConfigChanged();
            _lastMpConfigSyncFingerprint = fingerprint;
        }
        catch (Exception ex)
        {
            this.LogDebuggingWarning($"Failed to sync config: {ex.Message}");
        }
    }

    private string GetMpConfigSyncFingerprint()
    {
        // Only include fields which affect multiplayer gameplay logic, excluding custom question text/slots.
        if (Context.IsMainPlayer)
        {
            var hostSettings = BuildHostSettingsFromConfig(Config);
            return System.Text.Json.JsonSerializer.Serialize(hostSettings, ModDataJsonOptions);
        }

        var signature = new ClientMpSignature
        {
            FarmerCanReceiveQuestions = Config.FarmerCanReceiveQuestions,
            AllowSurpriseQuestions = Config.AllowSurpriseQuestions,
            EnableQuestionsForRoommates = Config.EnableQuestionsForRoommates,
            AllowRoommatePregnancies = Config.AllowRoommatePregnancies,
            PregnancyChoiceSetting = Config.PregnancyChoiceSetting,
            O_EnableQuestionsForRoommates = Config.O_EnableQuestionsForRoommates,
            O_AllowRoommatePregnancies = Config.O_AllowRoommatePregnancies,
            O_MinHeartsToAskForBaby = Config.O_MinHeartsToAskForBaby,
            O_PregnancyChoiceSetting = Config.O_PregnancyChoiceSetting,
            AdoptionSpouseQuestionMode = Config.AdoptionSpouseQuestionMode,
            MinHeartsToAskForBaby = Config.MinHeartsToAskForBaby,
            AskChanceAtMinHeartsPercent = Config.AskChanceAtMinHeartsPercent,
            AskChanceAtMaxHeartsPercent = Config.AskChanceAtMaxHeartsPercent,
            AskChanceDailyJitterPercent = Config.AskChanceDailyJitterPercent,
            AskChanceDailyJitterPercentPlayerPlayer = Config.AskChanceDailyJitterPercentPlayerPlayer,
            ImpossiblePairingTarget = Config.ImpossiblePairingTarget,
            AllowQuestionAtMaxChildren = Config.AllowQuestionAtMaxChildren,
            DebugMode = Config.DebugMode
        };

        return System.Text.Json.JsonSerializer.Serialize(signature, ModDataJsonOptions);
    }

    private sealed class ClientMpSignature
    {
        public bool FarmerCanReceiveQuestions { get; set; }
        public bool AllowSurpriseQuestions { get; set; }
        public bool EnableQuestionsForRoommates { get; set; }
        public bool AllowRoommatePregnancies { get; set; }
        public PregnancyChoiceMode PregnancyChoiceSetting { get; set; }
        public bool? O_EnableQuestionsForRoommates { get; set; }
        public bool? O_AllowRoommatePregnancies { get; set; }
        public int? O_MinHeartsToAskForBaby { get; set; }
        public PregnancyChoiceMode? O_PregnancyChoiceSetting { get; set; }
        public AdoptionSpouseQuestionMode AdoptionSpouseQuestionMode { get; set; }
        public int MinHeartsToAskForBaby { get; set; }
        public int AskChanceAtMinHeartsPercent { get; set; }
        public int AskChanceAtMaxHeartsPercent { get; set; }
        public int AskChanceDailyJitterPercent { get; set; }
        public int AskChanceDailyJitterPercentPlayerPlayer { get; set; }
        public ImpossiblePairingPregnantTarget ImpossiblePairingTarget { get; set; }
        public bool AllowQuestionAtMaxChildren { get; set; }
        public bool DebugMode { get; set; }
    }
}
