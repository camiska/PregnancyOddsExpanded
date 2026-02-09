using System;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using PregnancyOddsExpanded.Infrastructure;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded
{
internal sealed class ModEventManager : ModManagerBase
{
        internal ModEventManager(ModEntry mod)
            : base(mod)
        {
        }

        internal void RegisterEvents()
        {
            Helper.Events.GameLoop.GameLaunched += OnGameLaunched;
            Helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
            Helper.Events.GameLoop.Saving += Mod.Multiplayer.OnSaving;
            Helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
            Helper.Events.GameLoop.DayStarted += OnDayStarted;
            Helper.Events.GameLoop.UpdateTicking += Mod.ConfigMenu.OnUpdateTicking;
            Helper.Events.Multiplayer.PeerContextReceived += OnPeerContextReceived;

            Mod.Multiplayer.RegisterMultiplayerEvents();
        }

        private void OnGameLaunched(object? s, GameLaunchedEventArgs e)
        {
            Mod.Integrations.InitializeIntegrations();

            Mod.Pregnancy.InitializeModConfigReflection();

            Mod.GameStateQueries.RegisterGameStateQueries();

            if (Mod.Integrations.GmcmApi == null)
                return;

            Mod.ConfigMenu.RegisterConfigMenu();
        }

        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
            if (Context.IsMainPlayer)
            {
                Mod.Multiplayer.LoadFarmerStatesFromModData();
                Mod.Multiplayer.LoadNpcCycleStatesFromModData();

                Mod.Multiplayer.InitializeHostMultiplayerState();
            }
            else
            {
                Mod.Multiplayer.InitializeClientMultiplayerState();
            }

            if (Mod.Integrations.GmcmApi != null)
                Mod.ConfigMenu.RegisterConfigMenu();

            Mod.ConfigMenu.FlagGmcmRebuild();
        }

        private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
        {
            Mod.Pregnancy.ResetReflectionCache();
            Mod.Pregnancy.ResetPlannedParenthoodCache();
            Mod.Pregnancy.IsConfirmationQuestion = false;
            Mod.Multiplayer.ResetForTitle();
            Mod.ConfigMenu.ResetForTitle();
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            if (!Context.IsWorldReady)
                return;

            if (!Context.IsMainPlayer)
            {
                Mod.Multiplayer.ClearPendingFarmhandQuestionOverride("New Day");
                return;
            }

            if (Mod.Pregnancy.IsHaveMoreKidsIntegrationActive())
                return;

            Mod.Multiplayer.ClearScheduledQuestionsInternal();

            Mod.Pregnancy.LogDebugAllPairingsState("Day Started");

            foreach (Farmer farmer in Game1.getAllFarmers())
            {
                if (farmer != null)
                    ProcessDayStartForFarmer(farmer);
            }
        }
        private void OnPeerContextReceived(object? sender, PeerContextReceivedEventArgs e)
        {
            this.LogDebuggingInfo("Peer Context was received.");
        }

        private void ProcessDayStartForFarmer(Farmer farmer)
        {
            if (farmer == null)
                return;

            var pregnancy = Mod.Pregnancy;

            if (pregnancy.IsHaveMoreKidsIntegrationActive())
                return;

            ModConfig config = pregnancy.GetConfig(farmer);
            if (!config.EnableMod)
                return;

            bool isPlayerPlayer = pregnancy.IsPlayerPlayerCouple(farmer, out Farmer? playerSpouse);
            bool hasNpcSpouse = pregnancy.GetAllSpouses(farmer).Count > 0;
            if (!isPlayerPlayer && !hasNpcSpouse)
                return;

            FarmerPregnancyState? state = pregnancy.GetOrCreateState(farmer);
            if (state == null)
                return;

            pregnancy.LogDebugInfo(farmer, "Day Started");

            if (pregnancy.HasAnyExistingPregnancy(farmer))
                return;

            Friendship? spouseFriendship = farmer.GetSpouseFriendship();
            bool wasPregnant = state.WasPregnantYesterday;
            bool isPregnantNow = spouseFriendship?.NextBirthingDate != null;
            int currentChildCount = farmer.getChildrenCount();
            int previousChildCount = state.ChildCountBeforePregnancy ?? currentChildCount;

            state.WasPregnantYesterday = isPregnantNow;
            if (isPregnantNow && state.ChildCountBeforePregnancy == null)
                state.ChildCountBeforePregnancy = currentChildCount;

            if (wasPregnant && !isPregnantNow && currentChildCount > previousChildCount)
            {
                if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state.IsTryingForBaby)
                    pregnancy.StopTrying(farmer, state, "Child was born");

                state.ChildCountBeforePregnancy = null;

                if (config.Mode == PregnancyMode.Incremental)
                    state.IncrementalCurrentPercent = config.IncrementalStartPercent;
            }
            else if (!isPregnantNow)
            {
                state.ChildCountBeforePregnancy = null;
            }

            pregnancy.WriteFarmerStateToModData(farmer, state);

            if (!pregnancy.CanPregnancyAttemptOccur(farmer, isPlayerPlayer))
                return;

            if (isPlayerPlayer && playerSpouse != null)
            {
                if (farmer.UniqueMultiplayerID > playerSpouse.UniqueMultiplayerID)
                {
                    this.LogDebuggingInfo(
                        $"Skipping DayStarted processing for {farmer.displayName} - spouse {playerSpouse.displayName} has lower ID");
                    return;
                }
            }

            if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state.IsTryingForBaby)
            {
                if (pregnancy.ShouldAskConfirmStillTrying(farmer, state))
                    pregnancy.SchedulePregnancyQuestion(farmer, isPlayerPlayer, isConfirmation: true);
                else
                    pregnancy.DoPassivePregnancyRoll(farmer, isPlayerPlayer);
                return;
            }

            TrySchedulePregnancyQuestionWithChance(farmer, state, isPlayerPlayer);
        }

        private void TrySchedulePregnancyQuestionWithChance(Farmer who, FarmerPregnancyState state, bool isPlayerPlayer)
        {
            if (who == null || state == null)
                return;

            var pregnancy = Mod.Pregnancy;
            ModConfig config = pregnancy.GetConfig(who);

            bool inFertileWindow = false;
            bool forceCycleAsk = false;

            if (config.Mode == PregnancyMode.Cycle)
            {
                bool useNpcCycle = false;
                NpcCycleState? npcState = null;

                if (!isPlayerPlayer)
                {
                    NPC? spouse = pregnancy.ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                    if (spouse != null)
                    {
                        bool isImpossiblePairing = pregnancy.IsImpossiblePairingWithAllowedPregnancy(who, spouse);

                        if (isImpossiblePairing)
                        {
                            if (pregnancy.GetEffectiveImpossiblePairingTarget(who) == ImpossiblePairingPregnantTarget.Partner)
                            {
                                npcState = pregnancy.GetOrCreateNpcState(spouse);
                                pregnancy.EnsureNpcCycleInitializedForSeason(spouse, npcState);
                                useNpcCycle = true;
                            }
                        }
                        else
                        {
                            bool farmerCanImpregnate = pregnancy.CanFarmerGetOthersPregnant(who);
                            if (farmerCanImpregnate)
                            {
                                bool spouseFemale = spouse.Gender != Gender.Male;
                                bool isAdopt = spouse.isAdoptionSpouse();
                                if (spouseFemale && !isAdopt)
                                {
                                    npcState = pregnancy.GetOrCreateNpcState(spouse);
                                    pregnancy.EnsureNpcCycleInitializedForSeason(spouse, npcState);
                                    useNpcCycle = true;
                                }
                            }
                        }
                    }
                }

                if (useNpcCycle && npcState != null)
                {
                    inFertileWindow = pregnancy.IsTodayInNpcFertileWindow(npcState);
                    forceCycleAsk = inFertileWindow && (npcState.LastCycleFertileAskYear != Game1.year);
                }
                else if (pregnancy.CanFarmerBecomePregnantWithPartner(who,
                             pregnancy.ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false)))
                {
                    pregnancy.EnsureCycleInitializedForSeason(who, state);
                    inFertileWindow = pregnancy.IsTodayInFertileWindow(who, state);
                    forceCycleAsk = inFertileWindow && pregnancy.ShouldForceCycleAskThisYear(who, state);
                }
            }

            bool shouldSchedule = forceCycleAsk;

            if (!shouldSchedule)
            {
                double chance = pregnancy.ComputeAskChanceToday(who, state, isPlayerPlayer);
                if (chance > 0)
                    shouldSchedule = Game1.random.NextDouble() <= chance;
            }

            if (shouldSchedule)
                pregnancy.SchedulePregnancyQuestion(who, isPlayerPlayer);
        }
    }
}
