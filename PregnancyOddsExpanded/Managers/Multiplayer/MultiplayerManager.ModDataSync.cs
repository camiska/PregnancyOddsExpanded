using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Mods;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded
{

    internal sealed partial class MultiplayerManager
    {
        private const string FarmerStateModDataKey = ModEntry.ModId + "/FarmerState";
        private const string NpcCycleStateModDataKey = ModEntry.ModId + "/NpcCycleState";
        private const string GlobalStateModDataKey = ModEntry.ModId + "/GlobalState";
        private const int ModDataSchemaVersion = 1;

        private static readonly JsonSerializerOptions ModDataJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private sealed class ModDataEnvelope<T> where T : class
        {
            public int SchemaVersion { get; set; } = ModDataSchemaVersion;
            public T Data { get; set; } = null!;
        }


        internal MultiplayerHostSettings BuildHostSettingsFromConfig(ModConfig config)
        {
            return new MultiplayerHostSettings
            {
                EnableMod = config.EnableMod,
                EnablePregnancyOddsForPlayerNPC = config.EnablePregnancyOddsForPlayerNPC,
                EnablePregnancyOddsForPlayerPlayer = config.EnablePregnancyOddsForPlayerPlayer,
                BoostChanceOnSpecialDays = config.BoostChanceOnSpecialDays,
                Mode = config.Mode,
                NormalRngPercent = config.NormalRngPercent,
                IncrementalStartPercent = config.IncrementalStartPercent,
                IncrementalStepPercent = config.IncrementalStepPercent,
                IncrementalMaxPercent = config.IncrementalMaxPercent,
                CycleFertileWindow = config.CycleFertileWindow,
                CycleFertileChance = config.CycleFertileChance,
                CycleBaseChance = config.CycleBaseChance,
                TryingForBabyMode = config.TryingForBabyMode,
                ConfirmStillTryingEverySeasons = config.ConfirmStillTryingEverySeasons
            };
        }

        internal MultiplayerFarmerSettings BuildFarmerSettingsFromConfig(ModConfig config)
        {
            return new MultiplayerFarmerSettings
            {
                FarmerCanReceiveQuestions = config.FarmerCanReceiveQuestions,
                AllowSurpriseQuestions = config.AllowSurpriseQuestions,
                EnableQuestionsForRoommates = config.EnableQuestionsForRoommates,
                AllowRoommatePregnancies = config.AllowRoommatePregnancies,
                PregnancyChoiceSetting = config.PregnancyChoiceSetting,
                O_EnableQuestionsForRoommates = config.O_EnableQuestionsForRoommates,
                O_AllowRoommatePregnancies = config.O_AllowRoommatePregnancies,
                O_MinHeartsToAskForBaby = config.O_MinHeartsToAskForBaby,
                O_PregnancyChoiceSetting = config.O_PregnancyChoiceSetting,
                AdoptionSpouseQuestionMode = config.AdoptionSpouseQuestionMode,
                MinHeartsToAskForBaby = config.MinHeartsToAskForBaby,
                AskChanceAtMinHeartsPercent = config.AskChanceAtMinHeartsPercent,
                AskChanceAtMaxHeartsPercent = config.AskChanceAtMaxHeartsPercent,
                AskChanceDailyJitterPercent = config.AskChanceDailyJitterPercent,
                AskChanceDailyJitterPercentPlayerPlayer = config.AskChanceDailyJitterPercentPlayerPlayer,
                ImpossiblePairingTarget = config.ImpossiblePairingTarget,
                AllowQuestionAtMaxChildren = config.AllowQuestionAtMaxChildren,
                StillTryingQuestionNPC = config.StillTryingQuestionNPC,
                StillTryingQuestionPlayer = config.StillTryingQuestionPlayer,
                QuestionModePlayerNPC = config.QuestionModePlayerNPC,
                QuestionModePlayerPlayer = config.QuestionModePlayerPlayer,
                NpcQuestions = CloneQuestionSlots(config.NpcQuestions),
                PlayerQuestions = CloneQuestionSlots(config.PlayerQuestions),
                DebugMode = config.DebugMode
            };
        }


        internal MultiplayerHostSettings GetHostSettings()
        {
            if (!Context.IsMainPlayer && Context.IsMultiplayer)
            {
                if (_hostSettingsFromHost != null)
                    return _hostSettingsFromHost;

                LogMissingHostSettingsTrace("GetHostSettings");
            }

            return BuildHostSettingsFromConfig(Config);
        }

        private int _lastMissingHostSettingsLogDay = int.MinValue;

        private void LogMissingHostSettingsTrace(string context)
        {
            if (Context.IsMainPlayer || !Context.IsMultiplayer)
                return;

            int dayKey = Context.IsWorldReady ? Game1.Date.TotalDays : int.MinValue;
            if (_lastMissingHostSettingsLogDay == dayKey)
                return;

            _lastMissingHostSettingsLogDay = dayKey;
            this.LogDebuggingInfo($"{context}: Host settings have not been received yet by client. Using local fallback.");
        }

        internal bool CanApplyClientGameplayOverrides(string context)
        {
            if (Context.IsMainPlayer || !Context.IsMultiplayer)
                return true;

            if (_hostSettingsFromHost != null)
                return true;

            LogMissingHostSettingsTrace(context);
            return false;
        }


        private static bool TryGetModDataJson(ModDataDictionary? modData, string key, out string json)
        {
            json = "";
            return modData != null
                   && modData.TryGetValue(key, out json)
                   && !string.IsNullOrWhiteSpace(json);
        }

        private bool TryDeserializeModData<T>(string json, [NotNullWhen(true)] out T? value) where T : class
        {
            value = null;
            try
            {
                var wrapped = JsonSerializer.Deserialize<ModDataEnvelope<T>>(json, ModDataJsonOptions);
                if (wrapped?.Data == null)
                    return false;

                value = wrapped.Data;
                return true;
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to deserialize modData: {ex.Message}");
                return false;
            }
        }

        private static string SerializeModDataValue<T>(T value) where T : class
        {
            var wrapped = new ModDataEnvelope<T>
            {
                SchemaVersion = ModDataSchemaVersion,
                Data = value
            };

            return JsonSerializer.Serialize(wrapped, ModDataJsonOptions);
        }

        #region Farmer State Persistence (runtime state with optional ModData backup)


        internal FarmerPregnancyState GetFarmerStateInternal(Farmer? farmer)
        {
            if (farmer == null)
                return new FarmerPregnancyState();

            long farmerId = farmer.UniqueMultiplayerID;

            if (Context.IsMainPlayer)
            {
                return GetOrCreateFarmerState(farmerId);
            }

            if (_farmerStatesById.TryGetValue(farmerId, out var cached))
                return cached;


            if (TryGetModDataJson(farmer.modData, FarmerStateModDataKey, out string json) &&
                TryDeserializeModData(json, out FarmerPregnancyState? state))
            {
                _farmerStatesById[farmerId] = state;
                return state;
            }

            var fresh = new FarmerPregnancyState();
            _farmerStatesById[farmerId] = fresh;
            return fresh;
        }


        internal void PersistFarmerState(Farmer? farmer, FarmerPregnancyState state)
        {
            if (!Context.IsMainPlayer || farmer == null || state == null)
                return;

            try
            {
                string json = SerializeModDataValue(state);
                farmer.modData[FarmerStateModDataKey] = json;
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to persist farmer state: {ex.Message}");
            }
        }


        internal void LoadFarmerStatesFromModData()
        {
            if (!Context.IsMainPlayer)
                return;

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer == null) continue;

                if (TryGetModDataJson(farmer.modData, FarmerStateModDataKey, out string json) &&
                    TryDeserializeModData(json, out FarmerPregnancyState? state))
                {
                    _farmerStatesById[farmer.UniqueMultiplayerID] = state;
                    this.LogDebuggingInfo($"Loaded farmer state from ModData for {farmer.displayName}");
                }
            }
        }


        private void PersistAllFarmerStates()
        {
            if (!Context.IsMainPlayer)
                return;

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer == null) continue;

                long farmerId = farmer.UniqueMultiplayerID;
                if (_farmerStatesById.TryGetValue(farmerId, out var state))
                {
                    PersistFarmerState(farmer, state);
                }
            }
        }

        #endregion

        #region NPC Cycle State Persistence (runtime state with optional ModData backup)


        internal NpcCycleState GetNpcCycleStateInternal(NPC? npc)
        {
            if (npc == null)
                return new NpcCycleState();

            string npcName = npc.Name ?? "";


            if (Context.IsMainPlayer)
            {
                return GetOrCreateNpcCycleState(npcName);
            }

            if (_npcCycleStatesById.TryGetValue(npcName, out var cached))
                return cached;

            if (TryGetModDataJson(npc.modData, NpcCycleStateModDataKey, out string json) &&
                TryDeserializeModData(json, out NpcCycleState? state))
            {
                _npcCycleStatesById[npcName] = state;
                return state;
            }

            var fresh = new NpcCycleState();
            _npcCycleStatesById[npcName] = fresh;
            return fresh;
        }


        internal void PersistNpcCycleState(NPC? npc, NpcCycleState state)
        {
            if (!Context.IsMainPlayer || npc == null || state == null)
                return;

            try
            {
                string json = SerializeModDataValue(state);
                npc.modData[NpcCycleStateModDataKey] = json;
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to persist NPC cycle state: {ex.Message}");
            }
        }


        internal void LoadNpcCycleStatesFromModData()
        {
            if (!Context.IsMainPlayer)
                return;

            foreach (var location in Game1.locations)
            {
                if (location?.characters == null) continue;

                foreach (var npc in location.characters)
                {
                    if (npc == null || string.IsNullOrEmpty(npc.Name)) continue;

                    if (TryGetModDataJson(npc.modData, NpcCycleStateModDataKey, out string json) &&
                        TryDeserializeModData(json, out NpcCycleState? state))
                    {
                        _npcCycleStatesById[npc.Name] = state;
                        this.LogDebuggingInfo($"Loaded NPC cycle state from ModData for {npc.Name}");
                    }
                }
            }
        }


        private void PersistAllNpcCycleStates()
        {
            if (!Context.IsMainPlayer)
                return;

            foreach (string npcName in _npcCycleStatesById.Keys)
            {
                if (!_npcCycleStatesById.TryGetValue(npcName, out var state))
                    continue;

                NPC? npc = Game1.getCharacterFromName(npcName);
                if (npc == null)
                {
                    this.LogDebuggingInfo($"Skipping NPC cycle persistence for '{npcName}' because NPC was not found.");
                    continue;
                }

                PersistNpcCycleState(npc, state);
            }
        }

        #endregion

        #region Global State (Question History, Scheduled Questions)


        private MultiplayerGlobalState? _globalState;

        internal MultiplayerGlobalState GetGlobalState()
        {
            if (_globalState == null)
            {
                _globalState = new MultiplayerGlobalState();

                if (Context.IsMainPlayer && Game1.MasterPlayer != null &&
                    TryGetModDataJson(Game1.MasterPlayer.modData, GlobalStateModDataKey, out string json) &&
                    TryDeserializeModData(json, out MultiplayerGlobalState? loaded))
                {
                    _globalState = loaded;
                }
            }

            return _globalState;
        }


        private void PersistGlobalState()
        {
            if (!Context.IsMainPlayer || Game1.MasterPlayer == null || _globalState == null)
                return;

            try
            {
                string json = SerializeModDataValue(_globalState);
                Game1.MasterPlayer.modData[GlobalStateModDataKey] = json;
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to persist global state: {ex.Message}");
            }
        }


        internal void ClearScheduledQuestionsInternal()
        {
            var state = GetGlobalState();
            state.ScheduledQuestionsTonight.Clear();
        }


        internal void WriteGlobalStateToModData(MultiplayerGlobalState state)
        {
            _globalState = state;
        }

        #endregion

        #region Write Methods (update runtime storage on host)
        internal void WriteFarmerStateToModData(Farmer? farmer, FarmerPregnancyState state)
        {
            if (farmer == null || state == null)
                return;
            if (Context.IsMainPlayer)
            {
                _farmerStatesById[farmer.UniqueMultiplayerID] = state;
                if (Context.IsMultiplayer && Game1.player != null &&
                    farmer.UniqueMultiplayerID != Game1.player.UniqueMultiplayerID)
                {
                    SendFarmerStateSync(farmer.UniqueMultiplayerID, state,
                        playerIds: new[] { farmer.UniqueMultiplayerID });
                }
            }
            else if (Context.IsMultiplayer && Game1.player != null &&
                     farmer.UniqueMultiplayerID == Game1.player.UniqueMultiplayerID &&
                     Game1.MasterPlayer != null)
            {
                _farmerStatesById[farmer.UniqueMultiplayerID] = state;
                SendFarmerStateSync(farmer.UniqueMultiplayerID, state,
                    playerIds: new[] { Game1.MasterPlayer.UniqueMultiplayerID });
            }
        }

        internal void WriteNpcCycleStateToModData(NPC? npc, NpcCycleState state)
        {
            if (npc == null || state == null || string.IsNullOrEmpty(npc.Name))
                return;

            if (Context.IsMainPlayer)
            {
                _npcCycleStatesById[npc.Name] = state;
                PersistNpcCycleState(npc, state);
            }
            else if (Context.IsMultiplayer && Game1.MasterPlayer != null)
            {
                _npcCycleStatesById[npc.Name] = state;
                SendNpcCycleStateSync(npc.Name, state,
                    playerIds: new[] { Game1.MasterPlayer.UniqueMultiplayerID });
            }
        }

        internal MultiplayerFarmerOverrides GetFarmerOverrides(Farmer? farmer)
        {
            if (farmer == null)
                return new MultiplayerFarmerOverrides();

            return GetFarmerOverridesById(farmer.UniqueMultiplayerID) ?? new MultiplayerFarmerOverrides();
        }

        internal void WriteFarmerOverridesToModData(Farmer? farmer, MultiplayerFarmerOverrides overrides)
        {
            if (farmer == null || overrides == null)
                return;

            long farmerId = farmer.UniqueMultiplayerID;

            _farmerOverridesById[farmerId] = overrides;

            if (Context.IsMainPlayer)
                SendFarmerOverridesToPeers(farmerId);

            if (Game1.player != null && farmerId == Game1.player.UniqueMultiplayerID)
            {
                if (!_farmerSettingsById.TryGetValue(farmerId, out var settings))
                {
                    settings = new FarmerSettingsMessage();
                    _farmerSettingsById[farmerId] = settings;
                }

                settings.PregnanciesWithFarmerPossible = overrides.PregnanciesWithFarmerPossible;
                settings.FarmerCanReceiveQuestions = overrides.FarmerCanReceiveQuestions;
                settings.PregnancyChoiceSetting = overrides.PregnancyChoiceSetting;
                settings.EnableQuestionsForRoommates = overrides.EnableQuestionsForRoommates;
                settings.AllowRoommatePregnancies = overrides.AllowRoommatePregnancies;
                settings.AdoptionSpouseQuestionMode = overrides.AdoptionSpouseQuestionMode;
                settings.ImpossiblePairingTarget = overrides.ImpossiblePairingTarget;

                OnMultiplayerConfigChanged();
            }
        }


        internal ModConfig BuildEffectiveConfig(Farmer? farmer)
        {
            if (farmer == null || !Context.IsMultiplayer)
                return Config;

            if (Game1.player != null && farmer.UniqueMultiplayerID == Game1.player.UniqueMultiplayerID)
                return BuildEffectiveLocalConfig();

            if (Context.IsMainPlayer)
            {
                if (_farmerConfigById.TryGetValue(farmer.UniqueMultiplayerID, out var settings))
                    return BuildConfigFromFarmerSettings(settings);

                return Config;
            }

            var effective = CloneConfig(Config);
            ApplyHostSettings(effective, GetHostSettings());
            return effective;
        }

        private ModConfig BuildEffectiveLocalConfig()
        {
            if (Context.IsMainPlayer)
                return Config;

            var hostSettings = GetHostSettings();
            var effective = CloneConfig(Config);
            ApplyHostSettings(effective, hostSettings);
            return effective;
        }

        private ModConfig BuildConfigFromFarmerSettings(MultiplayerFarmerSettings settings)
        {
            var config = new ModConfig();
            ApplyFarmerSettings(config, settings);
            ApplyHostSettings(config, GetHostSettings());
            Mod.Pregnancy.EnsureQuestionSlots(config);
            return config;
        }

        private static void ApplyFarmerSettings(ModConfig config, MultiplayerFarmerSettings settings)
        {
            config.FarmerCanReceiveQuestions = settings.FarmerCanReceiveQuestions;
            config.AllowSurpriseQuestions = settings.AllowSurpriseQuestions;
            config.EnableQuestionsForRoommates = settings.EnableQuestionsForRoommates;
            config.AllowRoommatePregnancies = settings.AllowRoommatePregnancies;
            config.PregnancyChoiceSetting = settings.PregnancyChoiceSetting;
            config.O_EnableQuestionsForRoommates = settings.O_EnableQuestionsForRoommates;
            config.O_AllowRoommatePregnancies = settings.O_AllowRoommatePregnancies;
            config.O_MinHeartsToAskForBaby = settings.O_MinHeartsToAskForBaby;
            config.O_PregnancyChoiceSetting = settings.O_PregnancyChoiceSetting;
            config.AdoptionSpouseQuestionMode = settings.AdoptionSpouseQuestionMode;
            config.MinHeartsToAskForBaby = settings.MinHeartsToAskForBaby;
            config.AskChanceAtMinHeartsPercent = settings.AskChanceAtMinHeartsPercent;
            config.AskChanceAtMaxHeartsPercent = settings.AskChanceAtMaxHeartsPercent;
            config.AskChanceDailyJitterPercent = settings.AskChanceDailyJitterPercent;
            config.AskChanceDailyJitterPercentPlayerPlayer = settings.AskChanceDailyJitterPercentPlayerPlayer;
            config.ImpossiblePairingTarget = settings.ImpossiblePairingTarget;
            config.AllowQuestionAtMaxChildren = settings.AllowQuestionAtMaxChildren;
            config.StillTryingQuestionNPC = settings.StillTryingQuestionNPC;
            config.StillTryingQuestionPlayer = settings.StillTryingQuestionPlayer;
            config.QuestionModePlayerNPC = settings.QuestionModePlayerNPC;
            config.QuestionModePlayerPlayer = settings.QuestionModePlayerPlayer;
            config.NpcQuestions = CloneQuestionSlots(settings.NpcQuestions);
            config.PlayerQuestions = CloneQuestionSlots(settings.PlayerQuestions);
            config.DebugMode = settings.DebugMode;
        }

        private static List<QuestionSlot> CloneQuestionSlots(List<QuestionSlot>? slots)
        {
            var clone = new List<QuestionSlot>();
            if (slots == null)
                return clone;

            foreach (var slot in slots)
                clone.Add(CloneQuestionSlot(slot));

            return clone;
        }

        private static QuestionSlot CloneQuestionSlot(QuestionSlot? slot)
        {
            if (slot == null)
                return new QuestionSlot();

            return new QuestionSlot
            {
                Enabled = slot.Enabled,
                Text = slot.Text ?? "",
                Condition = slot.Condition,
                Season = slot.Season,
                Festival = slot.Festival,
                Weather = slot.Weather,
                Weekday = slot.Weekday,
                EventId = slot.EventId ?? "",
                MailFlag = slot.MailFlag ?? "",
                CustomGSQ = slot.CustomGSQ ?? "",
                Achievement = slot.Achievement,
                MinHeartLevel = slot.MinHeartLevel,
                ExactHeartLevel = slot.ExactHeartLevel
            };
        }

        private static ModConfig CloneConfig(ModConfig source)
        {
            return new ModConfig
            {
                EnableMod = source.EnableMod,
                EnablePregnancyOddsForPlayerNPC = source.EnablePregnancyOddsForPlayerNPC,
                EnablePregnancyOddsForPlayerPlayer = source.EnablePregnancyOddsForPlayerPlayer,
                FarmerCanReceiveQuestions = source.FarmerCanReceiveQuestions,
                AllowSurpriseQuestions = source.AllowSurpriseQuestions,
                EnableQuestionsForRoommates = source.EnableQuestionsForRoommates,
                AllowRoommatePregnancies = source.AllowRoommatePregnancies,
                PregnancyChoiceSetting = source.PregnancyChoiceSetting,
                O_EnableQuestionsForRoommates = source.O_EnableQuestionsForRoommates,
                O_AllowRoommatePregnancies = source.O_AllowRoommatePregnancies,
                O_MinHeartsToAskForBaby = source.O_MinHeartsToAskForBaby,
                O_PregnancyChoiceSetting = source.O_PregnancyChoiceSetting,
                AdoptionSpouseQuestionMode = source.AdoptionSpouseQuestionMode,
                ImpossiblePairingTarget = source.ImpossiblePairingTarget,
                BoostChanceOnSpecialDays = source.BoostChanceOnSpecialDays,
                Mode = source.Mode,
                NormalRngPercent = source.NormalRngPercent,
                MinHeartsToAskForBaby = source.MinHeartsToAskForBaby,
                IncrementalStartPercent = source.IncrementalStartPercent,
                IncrementalStepPercent = source.IncrementalStepPercent,
                IncrementalMaxPercent = source.IncrementalMaxPercent,
                CycleFertileWindow = source.CycleFertileWindow,
                CycleFertileChance = source.CycleFertileChance,
                CycleBaseChance = source.CycleBaseChance,
                AskChanceAtMinHeartsPercent = source.AskChanceAtMinHeartsPercent,
                AskChanceAtMaxHeartsPercent = source.AskChanceAtMaxHeartsPercent,
                AskChanceDailyJitterPercent = source.AskChanceDailyJitterPercent,
                AskChanceDailyJitterPercentPlayerPlayer = source.AskChanceDailyJitterPercentPlayerPlayer,
                AllowQuestionAtMaxChildren = source.AllowQuestionAtMaxChildren,
                TryingForBabyMode = source.TryingForBabyMode,
                ConfirmStillTryingEverySeasons = source.ConfirmStillTryingEverySeasons,
                StillTryingQuestionNPC = source.StillTryingQuestionNPC,
                StillTryingQuestionPlayer = source.StillTryingQuestionPlayer,
                QuestionModePlayerNPC = source.QuestionModePlayerNPC,
                QuestionModePlayerPlayer = source.QuestionModePlayerPlayer,
                NpcQuestions = source.NpcQuestions,
                PlayerQuestions = source.PlayerQuestions,
                DebugMode = source.DebugMode
            };
        }

        private static void ApplyHostSettings(ModConfig config, MultiplayerHostSettings settings)
        {
            config.EnableMod = settings.EnableMod;
            config.EnablePregnancyOddsForPlayerNPC = settings.EnablePregnancyOddsForPlayerNPC;
            config.EnablePregnancyOddsForPlayerPlayer = settings.EnablePregnancyOddsForPlayerPlayer;
            config.BoostChanceOnSpecialDays = settings.BoostChanceOnSpecialDays;
            config.Mode = settings.Mode;
            config.NormalRngPercent = settings.NormalRngPercent;
            config.IncrementalStartPercent = settings.IncrementalStartPercent;
            config.IncrementalStepPercent = settings.IncrementalStepPercent;
            config.IncrementalMaxPercent = settings.IncrementalMaxPercent;
            config.CycleFertileWindow = settings.CycleFertileWindow;
            config.CycleFertileChance = settings.CycleFertileChance;
            config.CycleBaseChance = settings.CycleBaseChance;
            config.TryingForBabyMode = settings.TryingForBabyMode;
            config.ConfirmStillTryingEverySeasons = settings.ConfirmStillTryingEverySeasons;
        }

        #endregion

        #region Save/Load Methods


        internal void OnSaving(object? sender, StardewModdingAPI.Events.SavingEventArgs e)
        {
            if (!Context.IsMainPlayer)
                return;

            PersistAllFarmerStates();
            PersistAllNpcCycleStates();
            PersistGlobalState();

            this.LogDebuggingInfo("Persisted all states to ModData");
        }


        private void ResetIncrementalStateIfNeeded(MultiplayerHostSettings settings)
        {
            if (settings.Mode != PregnancyMode.Incremental || !Context.IsWorldReady)
                return;

            if (!Context.IsMainPlayer)
                return;

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer == null)
                    continue;

                var state = GetOrCreateFarmerState(farmer.UniqueMultiplayerID);
                state.IncrementalCurrentPercent = settings.IncrementalStartPercent;
                WriteFarmerStateToModData(farmer, state);
            }
        }


        internal void OnGmcmFieldChanged(string fieldId, object value)
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return;

            if (!Context.IsMultiplayer)
                return;

            if (!IsMpSyncRelevantFieldId(fieldId))
                return;

            RequestMpConfigSyncDebounced();
        }

        private static bool IsMpSyncRelevantFieldId(string fieldId)
        {
            if (string.IsNullOrWhiteSpace(fieldId))
                return true;

            if (fieldId.StartsWith("npc_q", StringComparison.OrdinalIgnoreCase))
                return false;

            if (fieldId.StartsWith("player_q", StringComparison.OrdinalIgnoreCase))
                return false;

            if (fieldId.StartsWith("widetext_gmcm.Question.", StringComparison.OrdinalIgnoreCase))
                return false;

            if (fieldId.StartsWith("widetext_gmcm.StillTryingQuestion", StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }

        #endregion
    }
}
