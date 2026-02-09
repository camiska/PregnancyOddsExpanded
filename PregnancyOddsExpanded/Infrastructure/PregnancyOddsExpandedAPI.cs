using System.Diagnostics.CodeAnalysis;
using PregnancyOddsExpanded.Infrastructure;
using StardewModdingAPI;
using StardewValley;

namespace PregnancyOddsExpanded
{
    public class PregnancyOddsExpandedAPI : IPregnancyOddsExpandedAPI
    {
        private readonly ModEntry _mod;

        internal PregnancyOddsExpandedAPI(ModEntry mod)
        {
            _mod = mod;
        }

        private bool TryGetCurrentFarmer([NotNullWhen(true)] out Farmer? farmer)
        {
            farmer = Game1.player;
            return Context.IsWorldReady && farmer != null;
        }

        #region Query Current State

        /// <inheritdoc />
        public bool IsEnabledForNPCMarriages()
        {
            var hostSettings = _mod.Pregnancy.GetHostSettings();
            return hostSettings.EnableMod && hostSettings.EnablePregnancyOddsForPlayerNPC;
        }

        /// <inheritdoc />
        public bool IsEnabledForPlayerMarriages()
        {
            var hostSettings = _mod.Pregnancy.GetHostSettings();
            return hostSettings.EnableMod && hostSettings.EnablePregnancyOddsForPlayerPlayer;
        }

        /// <inheritdoc />
        public bool IsTryingForBaby(Farmer farmer)
        {
            if (farmer == null)
                return false;

            var state = _mod.Pregnancy.GetOrCreateStatePublic(farmer);
            return state?.IsTryingForBaby ?? false;
        }

        /// <inheritdoc />
        public int GetCurrentPregnancyChance(Farmer farmer, bool isPlayerPlayer)
        {
            if (farmer == null)
                return 0;

            return _mod.Pregnancy.GetPregnancySuccessPercentPublic(farmer, isPlayerPlayer);
        }

        /// <inheritdoc />
        public bool IsInFertileWindow(Farmer farmer)
        {
            if (farmer == null)
                return false;

            if (_mod.Pregnancy.GetHostSettings().Mode != PregnancyMode.Cycle)
                return false;

            var state = _mod.Pregnancy.GetOrCreateStatePublic(farmer);
            if (state == null)
                return false;

            return _mod.Pregnancy.IsTodayInFertileWindowPublic(farmer, state);
        }

        #endregion

        #region Fertility Cycle Info

        /// <inheritdoc />
        public (int start, int end)? GetFertileWindow(Farmer farmer)
        {
            if (farmer == null)
                return null;

            if (_mod.Pregnancy.GetHostSettings().Mode != PregnancyMode.Cycle)
                return null;

            var state = _mod.Pregnancy.GetOrCreateStatePublic(farmer);
            if (state == null || !state.CycleOvulationDay.HasValue)
                return null;

            return _mod.Pregnancy.GetCycleWindowPublic(state);
        }

        /// <inheritdoc />
        public (int start, int end)? GetNpcFertileWindow(NPC spouse)
        {
            if (spouse == null)
                return null;

            if (_mod.Pregnancy.GetHostSettings().Mode != PregnancyMode.Cycle)
                return null;

            var state = _mod.Pregnancy.GetOrCreateNpcStatePublic(spouse);
            if (state == null || !state.CycleOvulationDay.HasValue)
                return null;

            return _mod.Pregnancy.GetNpcCycleWindowPublic(state);
        }

        #endregion

        #region Farmer State Queries

        /// <inheritdoc />
        public bool GetFarmerCanReceiveQuestions(Farmer farmer)
        {
            if (farmer == null)
                return true;

            return _mod.Pregnancy.GetEffectiveFarmerCanReceiveQuestionsPublic(farmer);
        }

        /// <inheritdoc />
        public bool GetPregnanciesWithFarmerPossible(Farmer farmer)
        {
            if (farmer == null)
                return true;

            return _mod.Pregnancy.ArePregnanciesWithFarmerPossiblePublic(farmer);
        }

        /// <inheritdoc />
        public string GetPregnancyMode()
        {
            return _mod.Pregnancy.GetHostSettings().Mode.ToString();
        }

        /// <inheritdoc />
        public int GetMinHeartsForPregnancy(Farmer? farmer = null)
        {
            if (farmer == null && TryGetCurrentFarmer(out var currentFarmer))
                farmer = currentFarmer;

            return _mod.Pregnancy.GetEffectiveMinHeartsFromMods(farmer);
        }

        /// <inheritdoc />
        public double GetCurrentAskChance(Farmer farmer, bool isPlayerPlayer)
        {
            if (farmer == null)
                return 0.0;

            var state = _mod.Pregnancy.GetOrCreateStatePublic(farmer);
            if (state == null)
                return 0.0;

            return _mod.Pregnancy.ComputeAskChanceTodayPublic(farmer, state, isPlayerPlayer);
        }

        #endregion

        #region Pregnancy Status

        /// <inheritdoc />
        public bool IsPregnant(Farmer farmer)
        {
            if (farmer == null)
                return false;

            return PregnancyTokenHelper.GetFarmerPregnancyInfo(farmer, null) != null;
        }

        /// <inheritdoc />
        public bool IsPregnantWith(Farmer farmer, string partnerName)
        {
            if (farmer == null || string.IsNullOrEmpty(partnerName))
                return false;

            return PregnancyTokenHelper.GetFarmerPregnancyInfo(farmer, partnerName) != null;
        }

        /// <inheritdoc />
        public bool IsNpcPregnant(NPC npc)
        {
            if (npc == null)
                return false;

            return PregnancyTokenHelper.GetNpcPregnancyInfo(npc, null) != null;
        }

        /// <inheritdoc />
        public PregnancyInfo? GetPregnancyInfo(Farmer farmer, string? partnerName = null)
        {
            if (farmer == null)
                return null;

            return PregnancyTokenHelper.GetFarmerPregnancyInfo(farmer, partnerName);
        }

        /// <inheritdoc />
        public PregnancyInfo? GetNpcPregnancyInfo(NPC npc)
        {
            if (npc == null)
                return null;

            return PregnancyTokenHelper.GetNpcPregnancyInfo(npc, null);
        }

        /// <inheritdoc />
        public int GetDaysPregnant(Farmer farmer)
        {
            if (farmer == null)
                return -1;

            var info = PregnancyTokenHelper.GetFarmerPregnancyInfo(farmer, null);
            return info?.DaysPregnant ?? -1;
        }

        /// <inheritdoc />
        public int GetDaysUntilBirth(Farmer farmer)
        {
            if (farmer == null)
                return -1;

            var info = PregnancyTokenHelper.GetFarmerPregnancyInfo(farmer, null);
            return info?.DaysUntilBirth ?? -1;
        }

        #endregion

        #region Configuration Settings

        /// <inheritdoc />
        public bool GetEnableQuestionsForRoommates(Farmer? farmer = null)
        {
            if (farmer == null && TryGetCurrentFarmer(out var currentFarmer))
                farmer = currentFarmer;

            return _mod.Pregnancy.GetEffectiveEnableQuestionsForRoommates(farmer);
        }

        /// <inheritdoc />
        public bool GetAllowRoommatePregnancies(Farmer? farmer = null)
        {
            if (farmer == null && TryGetCurrentFarmer(out var currentFarmer))
                farmer = currentFarmer;

            return _mod.Pregnancy.GetEffectiveAllowRoommatePregnancies(farmer);
        }

        /// <inheritdoc />
        public string GetAdoptionSpouseQuestionMode(Farmer? farmer = null)
        {
            if (farmer == null && TryGetCurrentFarmer(out var currentFarmer))
                farmer = currentFarmer;

            return _mod.Pregnancy.GetEffectiveAdoptionSpouseQuestionMode(farmer).ToString();
        }

        /// <inheritdoc />
        public string GetPregnancyChoiceSetting(Farmer? farmer = null)
        {
            if (farmer == null && TryGetCurrentFarmer(out var currentFarmer))
                farmer = currentFarmer;

            return _mod.Pregnancy.GetEffectivePregnancyChoiceSetting(farmer).ToString();
        }

        /// <inheritdoc />
        public string GetImpossiblePairingTarget(Farmer? farmer = null)
        {
            if (farmer == null && TryGetCurrentFarmer(out var currentFarmer))
                farmer = currentFarmer;

            return _mod.Pregnancy.GetEffectiveImpossiblePairingTarget(farmer).ToString();
        }

        /// <inheritdoc />
        public void ClearScheduledQuestions()
        {
            _mod.GameStateQueries.ClearScheduledQuestions();
        }

        #endregion
    }
}
