using System;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Events;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded
{

    internal static class MessageTypes
    {
        // Client to Host: Per-player gameplay preferences
        public const string FarmerSettings = "FarmerSettings";

        // Client to Host: Per-player config settings.
        public const string FarmerConfig = "FarmerConfig";

        // Host to Clients: Host-controlled settings
        public const string HostSettings = "HostSettings";

        // Host to Clients: Derived per-farmer overrides.
        public const string FarmerOverrides = "FarmerOverrides";

        // Client <-> Host: Farmer state sync.
        public const string FarmerStateSync = "FarmerStateSync";

        // Client <-> Host: NPC cycle state sync.
        public const string NpcCycleStateSync = "NpcCycleStateSync";

        // Host to Target Client: request to set a local farm event override.
        public const string FarmhandQuestionOverride = "FarmhandQuestionOverride";
    }


    internal sealed class FarmerSettingsMessage
    {
        public bool? PregnanciesWithFarmerPossible { get; set; }
        public bool? FarmerCanReceiveQuestions { get; set; }
        public PregnancyChoiceMode? PregnancyChoiceSetting { get; set; }
        public bool? EnableQuestionsForRoommates { get; set; }
        public bool? AllowRoommatePregnancies { get; set; }
        public AdoptionSpouseQuestionMode? AdoptionSpouseQuestionMode { get; set; }
        public ImpossiblePairingPregnantTarget? ImpossiblePairingTarget { get; set; }
    }


    internal sealed class FarmerOverridesMessage
    {
        public long FarmerId { get; set; }
        public MultiplayerFarmerOverrides Overrides { get; set; } = new();
    }


    internal sealed class FarmerStateSyncMessage
    {
        public long FarmerId { get; set; }
        public FarmerPregnancyState State { get; set; } = new();
    }


    internal sealed class NpcCycleStateSyncMessage
    {
        public string? NpcName { get; set; }
        public NpcCycleState State { get; set; } = new();
    }


    internal sealed class FarmhandQuestionOverrideMessage
    {
        public long FarmerId { get; set; }
        public ScheduledQuestion? ScheduledQuestion { get; set; }
        public bool IsConfirmation { get; set; }
        public int WhichQuestion { get; set; }
        public int GameDay { get; set; }
        public int GameYear { get; set; }
        public string? GameSeason { get; set; }
    }


    internal sealed partial class MultiplayerManager
    {

        private readonly Dictionary<long, FarmerSettingsMessage> _farmerSettingsById = new();


        private readonly Dictionary<long, MultiplayerFarmerSettings> _farmerConfigById = new();


        private readonly Dictionary<long, MultiplayerFarmerOverrides> _farmerOverridesById = new();


        private readonly Dictionary<long, FarmerPregnancyState> _farmerStatesById = new();


        private readonly Dictionary<string, NpcCycleState> _npcCycleStatesById = new();


        private MultiplayerHostSettings? _hostSettingsFromHost;


        private FarmhandQuestionOverrideMessage? _pendingFarmhandQuestionOverride;


        internal void RegisterMultiplayerEvents()
        {
            Helper.Events.Multiplayer.ModMessageReceived += this.OnModMessageReceived;
            Helper.Events.Multiplayer.PeerConnected += this.OnPeerConnected;
        }


        private void OnPeerConnected(object? sender, PeerConnectedEventArgs e)
        {
            if (!Context.IsWorldReady)
                return;


            if (!Context.IsMainPlayer)
            {
                SendFarmerSettingsToHost();
                SendFarmerConfigToHost();
                return;
            }


            SendHostSettingsToPeers(new[] { e.Peer.PlayerID });
            SendAllFarmerOverridesToPeers(new[] { e.Peer.PlayerID });
        }


        private void OnModMessageReceived(object? sender, ModMessageReceivedEventArgs e)
        {
            if (e.FromModID != ModId)
                return;

            switch (e.Type)
            {
                case MessageTypes.FarmerSettings:
                    if (Context.IsMainPlayer)
                        HandleFarmerSettingsMessage(e);
                    break;

                case MessageTypes.FarmerConfig:
                    if (Context.IsMainPlayer)
                        HandleFarmerConfigMessage(e);
                    break;

                case MessageTypes.HostSettings:
                    if (!Context.IsMainPlayer)
                        HandleHostSettingsMessage(e);
                    break;

                case MessageTypes.FarmerOverrides:
                    if (!Context.IsMainPlayer)
                        HandleFarmerOverridesMessage(e);
                    break;

                case MessageTypes.FarmerStateSync:
                    HandleFarmerStateSyncMessage(e);
                    break;

                case MessageTypes.NpcCycleStateSync:
                    HandleNpcCycleStateSyncMessage(e);
                    break;

                case MessageTypes.FarmhandQuestionOverride:
                    if (!Context.IsMainPlayer)
                        HandleFarmhandQuestionOverrideMessage(e);
                    break;
            }
        }


        internal void SendFarmhandQuestionOverride(long farmerId, ScheduledQuestion scheduledQuestion, int whichQuestion,
            bool isConfirmation)
        {
            if (!Context.IsMainPlayer || !Context.IsMultiplayer || Game1.player == null)
                return;

            var message = new FarmhandQuestionOverrideMessage
            {
                FarmerId = farmerId,
                ScheduledQuestion = scheduledQuestion,
                WhichQuestion = whichQuestion,
                IsConfirmation = isConfirmation,
                GameDay = Game1.dayOfMonth,
                GameYear = Game1.year,
                GameSeason = Game1.currentSeason
            };

            Helper.Multiplayer.SendMessage(
                message,
                MessageTypes.FarmhandQuestionOverride,
                modIDs: new[] { ModId },
                playerIDs: new[] { farmerId }
            );

            this.LogDebuggingInfo($"Sent FarmhandQuestionOverride to {farmerId}: Which={whichQuestion}, Confirm={isConfirmation}, Day={message.GameDay}");
        }


        private void HandleFarmhandQuestionOverrideMessage(ModMessageReceivedEventArgs e)
        {
            if (Context.IsMainPlayer || Game1.player == null)
                return;

            try
            {
                var message = e.ReadAs<FarmhandQuestionOverrideMessage>();
                if (message == null)
                    return;

                if (message.FarmerId != Game1.player.UniqueMultiplayerID)
                    return;

                bool isToday = message.GameDay == Game1.dayOfMonth
                               && message.GameYear == Game1.year
                               && string.Equals(message.GameSeason, Game1.currentSeason, StringComparison.Ordinal);
                if (!isToday)
                {
                    this.LogDebuggingInfo($"Ignoring stale FarmhandQuestionOverride for {message.FarmerId}: message day {message.GameSeason} {message.GameDay}, year {message.GameYear}, current day {Game1.currentSeason} {Game1.dayOfMonth}, year {Game1.year}");
                    return;
                }

                _pendingFarmhandQuestionOverride = message;
                Mod.Pregnancy.IsConfirmationQuestion = message.IsConfirmation;

                if (message.WhichQuestion is not (1 or 3))
                {
                    this.LogDebuggingInfo($"Ignoring FarmhandQuestionOverride with invalid whichQuestion={message.WhichQuestion} for {message.FarmerId}");
                    return;
                }

                Game1.farmEventOverride = new QuestionEvent(message.WhichQuestion);
                this.LogDebuggingInfo($"Applied FarmhandQuestionOverride locally for {message.FarmerId}: Which={message.WhichQuestion}, Confirm={message.IsConfirmation}");
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse FarmhandQuestionOverride: {ex.Message}");
            }
        }


        internal void ClearPendingFarmhandQuestionOverride(string reason)
        {
            if (Context.IsMainPlayer)
                return;

            if (_pendingFarmhandQuestionOverride != null)
                this.LogDebuggingInfo($"Clearing pending FarmhandQuestionOverride ({reason}).");

            _pendingFarmhandQuestionOverride = null;
        }


        private void SendFarmerSettingsToHost()
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return;


            if (!Context.IsMultiplayer || Context.IsMainPlayer)
            {
                StoreLocalFarmerSettings(Game1.player.UniqueMultiplayerID);
                return;
            }

            var message = BuildFarmerSettingsMessage();
            Helper.Multiplayer.SendMessage(
                message,
                MessageTypes.FarmerSettings,
                modIDs: new[] { ModId }
            );

            this.LogDebuggingInfo($"Sent FarmerSettings to host: PregnanciesWithFarmerPossible={message.PregnanciesWithFarmerPossible}, FarmerCanReceiveQuestions={message.FarmerCanReceiveQuestions}, PregnancyChoiceSetting={message.PregnancyChoiceSetting}");
        }


        private void SendFarmerConfigToHost()
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return;


            if (!Context.IsMultiplayer || Context.IsMainPlayer)
            {
                StoreLocalFarmerConfig(Game1.player.UniqueMultiplayerID);
                return;
            }

            var settings = BuildFarmerSettingsFromConfig(Config);
            Helper.Multiplayer.SendMessage(
                settings,
                MessageTypes.FarmerConfig,
                modIDs: new[] { ModId }
            );

            this.LogDebuggingInfo($"Sent FarmerConfig to host for {Game1.player.UniqueMultiplayerID}");
        }


        private FarmerSettingsMessage BuildFarmerSettingsMessage()
        {
            var overrides = Game1.player != null
                ? GetFarmerOverrides(Game1.player)
                : new MultiplayerFarmerOverrides();


            return new FarmerSettingsMessage
            {
                PregnanciesWithFarmerPossible = overrides.PregnanciesWithFarmerPossible,
                FarmerCanReceiveQuestions = overrides.FarmerCanReceiveQuestions ?? Config.FarmerCanReceiveQuestions,
                PregnancyChoiceSetting = overrides.PregnancyChoiceSetting ?? Config.PregnancyChoiceSetting,
                EnableQuestionsForRoommates = overrides.EnableQuestionsForRoommates,
                AllowRoommatePregnancies = overrides.AllowRoommatePregnancies,
                AdoptionSpouseQuestionMode = overrides.AdoptionSpouseQuestionMode,
                ImpossiblePairingTarget = overrides.ImpossiblePairingTarget
            };
        }


        private void StoreLocalFarmerSettings(long farmerId)
        {
            var message = BuildFarmerSettingsMessage();
            _farmerSettingsById[farmerId] = message;
            RecomputeFarmerOverrides(farmerId);

            this.LogDebuggingInfo($"Stored local farmer settings for {farmerId}");
        }


        private void StoreLocalFarmerConfig(long farmerId)
        {
            var settings = BuildFarmerSettingsFromConfig(Config);
            _farmerConfigById[farmerId] = settings;
            this.LogDebuggingInfo($"Stored local farmer config for {farmerId}");
        }


        private void HandleFarmerSettingsMessage(ModMessageReceivedEventArgs e)
        {
            if (!Context.IsMainPlayer)
                return;

            try
            {
                var message = e.ReadAs<FarmerSettingsMessage>();
                if (message == null)
                {
                    this.LogDebuggingInfo($"Received null FarmerSettings from player {e.FromPlayerID}");
                    return;
                }

                _farmerSettingsById[e.FromPlayerID] = message;
                RecomputeFarmerOverrides(e.FromPlayerID);

                this.LogDebuggingInfo($"Received FarmerSettings from player {e.FromPlayerID}: PregnanciesWithFarmerPossible={message.PregnanciesWithFarmerPossible}, FarmerCanReceiveQuestions={message.FarmerCanReceiveQuestions}");
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse FarmerSettings from {e.FromPlayerID}: {ex.Message}");
            }
        }


        private void HandleFarmerConfigMessage(ModMessageReceivedEventArgs e)
        {
            if (!Context.IsMainPlayer)
                return;

            try
            {
                var settings = e.ReadAs<MultiplayerFarmerSettings>();
                if (settings == null)
                {
                    this.LogDebuggingInfo($"Received null FarmerConfig from player {e.FromPlayerID}");
                    return;
                }

                _farmerConfigById[e.FromPlayerID] = settings;
                this.LogDebuggingInfo($"Received FarmerConfig from player {e.FromPlayerID}");
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse FarmerConfig from {e.FromPlayerID}: {ex.Message}");
            }
        }


        private void RecomputeFarmerOverrides(long farmerId)
        {
            if (!Context.IsMainPlayer)
                return;

            var farmer = Game1.GetPlayer(farmerId);
            if (farmer == null)
                return;

            bool allowPlayerPlayerOverrides = Mod.Pregnancy.HasFreeLove || Mod.Pregnancy.HasPolyamorySweetLove || !Context.IsMultiplayer;

            var overrides = new MultiplayerFarmerOverrides();


            if (_farmerSettingsById.TryGetValue(farmerId, out var settings))
            {
                if (allowPlayerPlayerOverrides)
                {
                    overrides.PregnanciesWithFarmerPossible = settings.PregnanciesWithFarmerPossible;
                    overrides.FarmerCanReceiveQuestions = settings.FarmerCanReceiveQuestions;
                }

                overrides.PregnancyChoiceSetting = settings.PregnancyChoiceSetting;
                overrides.EnableQuestionsForRoommates = settings.EnableQuestionsForRoommates;
                overrides.AllowRoommatePregnancies = settings.AllowRoommatePregnancies;
                overrides.AdoptionSpouseQuestionMode = settings.AdoptionSpouseQuestionMode;
                overrides.ImpossiblePairingTarget = settings.ImpossiblePairingTarget;
            }

            if (allowPlayerPlayerOverrides && Mod.Pregnancy.IsPlayerPlayerCouple(farmer, out var playerSpouse) &&
                playerSpouse != null)
            {
                long spouseId = playerSpouse.UniqueMultiplayerID;
                if (_farmerSettingsById.TryGetValue(spouseId, out var spouseSettings))
                {

                    if (settings?.PregnanciesWithFarmerPossible == false ||
                        spouseSettings.PregnanciesWithFarmerPossible == false)
                    {
                        overrides.PregnanciesWithFarmerPossible = false;
                    }
                }
            }

            _farmerOverridesById[farmerId] = overrides;

            if (Context.IsMainPlayer)
                SendFarmerOverridesToPeers(farmerId);
        }


        private void HandleHostSettingsMessage(ModMessageReceivedEventArgs e)
        {
            try
            {
                var settings = e.ReadAs<MultiplayerHostSettings>();
                if (settings == null)
                    return;

                _hostSettingsFromHost = settings;
                this.LogDebuggingInfo($"Received HostSettings: Mode={settings.Mode}, TryingMode={settings.TryingForBabyMode}");
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse HostSettings: {ex.Message}");
            }
        }


        private void HandleFarmerOverridesMessage(ModMessageReceivedEventArgs e)
        {
            try
            {
                var message = e.ReadAs<FarmerOverridesMessage>();
                if (message == null)
                    return;

                _farmerOverridesById[message.FarmerId] = message.Overrides;
                this.LogDebuggingInfo($"Received FarmerOverrides for {message.FarmerId}");
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse FarmerOverrides: {ex.Message}");
            }
        }


        private void HandleFarmerStateSyncMessage(ModMessageReceivedEventArgs e)
        {
            try
            {
                var message = e.ReadAs<FarmerStateSyncMessage>();
                if (message == null)
                    return;

                if (Context.IsMainPlayer)
                {
                    if (message.FarmerId != e.FromPlayerID)
                        return;

                    _farmerStatesById[message.FarmerId] = message.State;
                }
                else
                {
                    if (Game1.player == null || message.FarmerId != Game1.player.UniqueMultiplayerID)
                        return;

                    _farmerStatesById[message.FarmerId] = message.State;
                }
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse FarmerStateSync: {ex.Message}");
            }
        }


        private void HandleNpcCycleStateSyncMessage(ModMessageReceivedEventArgs e)
        {
            try
            {
                var message = e.ReadAs<NpcCycleStateSyncMessage>();
                if (message == null || string.IsNullOrWhiteSpace(message.NpcName))
                    return;

                _npcCycleStatesById[message.NpcName] = message.State;
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to parse NpcCycleStateSync: {ex.Message}");
            }
        }


        internal FarmerSettingsMessage? GetFarmerSettingsById(long farmerId)
        {
            return _farmerSettingsById.TryGetValue(farmerId, out var settings) ? settings : null;
        }


        internal MultiplayerFarmerOverrides? GetFarmerOverridesById(long farmerId)
        {
            return _farmerOverridesById.TryGetValue(farmerId, out var overrides) ? overrides : null;
        }


        internal FarmerPregnancyState GetOrCreateFarmerState(long farmerId)
        {
            if (!_farmerStatesById.TryGetValue(farmerId, out var state))
            {
                state = new FarmerPregnancyState();
                _farmerStatesById[farmerId] = state;
            }
            return state;
        }


        internal NpcCycleState GetOrCreateNpcCycleState(string npcName)
        {
            if (string.IsNullOrEmpty(npcName))
                return new NpcCycleState();

            if (!_npcCycleStatesById.TryGetValue(npcName, out var state))
            {
                state = new NpcCycleState();
                _npcCycleStatesById[npcName] = state;
            }
            return state;
        }


        private void ClearMultiplayerState()
        {
            _farmerSettingsById.Clear();
            _farmerConfigById.Clear();
            _farmerOverridesById.Clear();
            _farmerStatesById.Clear();
            _npcCycleStatesById.Clear();
            _hostSettingsFromHost = null;
            _pendingFarmhandQuestionOverride = null;
        }


        internal void InitializeHostMultiplayerState()
        {
            if (!Context.IsMainPlayer)
                return;

            if (Game1.player != null)
            {
                StoreLocalFarmerSettings(Game1.player.UniqueMultiplayerID);
                StoreLocalFarmerConfig(Game1.player.UniqueMultiplayerID);
            }

            SendHostSettingsToPeers();
            SendAllFarmerOverridesToPeers();

            this.LogDebuggingInfo("Host multiplayer state initialized");

            this._pendingMpConfigSync = false;
            this._mpConfigSyncTicksRemaining = 0;
            this._lastMpConfigSyncFingerprint = this.GetMpConfigSyncFingerprint();
        }


        internal void InitializeClientMultiplayerState()
        {
            if (Context.IsMainPlayer)
                return;

            SendFarmerSettingsToHost();
            SendFarmerConfigToHost();

            this.LogDebuggingInfo("Client settings sent to host");

            this._pendingMpConfigSync = false;
            this._mpConfigSyncTicksRemaining = 0;
            this._lastMpConfigSyncFingerprint = this.GetMpConfigSyncFingerprint();
        }


        internal void OnMultiplayerConfigChanged()
        {
            if (!Context.IsWorldReady)
                return;

            if (Context.IsMainPlayer)
            {
                if (Game1.player != null)
                {
                    StoreLocalFarmerSettings(Game1.player.UniqueMultiplayerID);
                    StoreLocalFarmerConfig(Game1.player.UniqueMultiplayerID);
                }
                ResetIncrementalStateIfNeeded(GetHostSettings());
                SendHostSettingsToPeers();
            }
            else
            {
                SendFarmerSettingsToHost();
                SendFarmerConfigToHost();
            }

            this._pendingMpConfigSync = false;
            this._mpConfigSyncTicksRemaining = 0;
            this._lastMpConfigSyncFingerprint = this.GetMpConfigSyncFingerprint();
        }

        private void SendHostSettingsToPeers(long[]? playerIds = null)
        {
            if (!Context.IsMainPlayer || !Context.IsMultiplayer)
                return;

            var settings = BuildHostSettingsFromConfig(Config);
            Helper.Multiplayer.SendMessage(
                settings,
                MessageTypes.HostSettings,
                modIDs: new[] { ModId },
                playerIDs: playerIds
            );
        }

        private void SendAllFarmerOverridesToPeers(long[]? playerIds = null)
        {
            if (!Context.IsMainPlayer || !Context.IsMultiplayer)
                return;

            foreach (var pair in _farmerOverridesById)
            {
                SendFarmerOverridesToPeers(pair.Key, playerIds);
            }
        }

        private void SendFarmerOverridesToPeers(long farmerId, long[]? playerIds = null)
        {
            if (!Context.IsMainPlayer || !Context.IsMultiplayer)
                return;

            if (!_farmerOverridesById.TryGetValue(farmerId, out var overrides))
                overrides = new MultiplayerFarmerOverrides();

            var message = new FarmerOverridesMessage
            {
                FarmerId = farmerId,
                Overrides = overrides
            };

            Helper.Multiplayer.SendMessage(
                message,
                MessageTypes.FarmerOverrides,
                modIDs: new[] { ModId },
                playerIDs: playerIds
            );
        }

        private void SendFarmerStateSync(long farmerId, FarmerPregnancyState state, long[]? playerIds = null)
        {
            if (!Context.IsMultiplayer)
                return;

            var message = new FarmerStateSyncMessage
            {
                FarmerId = farmerId,
                State = state
            };

            Helper.Multiplayer.SendMessage(
                message,
                MessageTypes.FarmerStateSync,
                modIDs: new[] { ModId },
                playerIDs: playerIds
            );
        }

        private void SendNpcCycleStateSync(string npcName, NpcCycleState state, long[]? playerIds = null)
        {
            if (!Context.IsMultiplayer || string.IsNullOrWhiteSpace(npcName))
                return;

            var message = new NpcCycleStateSyncMessage
            {
                NpcName = npcName,
                State = state
            };

            Helper.Multiplayer.SendMessage(
                message,
                MessageTypes.NpcCycleStateSync,
                modIDs: new[] { ModId },
                playerIDs: playerIds
            );
        }


    }
}
