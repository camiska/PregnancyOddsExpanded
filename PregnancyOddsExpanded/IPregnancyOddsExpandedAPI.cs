using StardewValley;

namespace PregnancyOddsExpanded
{
    /// <summary> Use <c>Helper.ModRegistry.GetApi&lt;IPregnancyOddsExpandedAPI&gt;("camiska.PregnancyOddsExpanded")</c> to grab an instance. </summary>
    public interface IPregnancyOddsExpandedAPI
    {
        #region Query Current State

        /// <summary> See if Pregnancy Odds are enabled for PlayerxNPC couples. </summary>
        bool IsEnabledForNPCMarriages();

        /// <summary> See if Pregnancy Odds are enabled for PlayerxPlayer couples. </summary>
        bool IsEnabledForPlayerMarriages();

        /// <summary> See if the farmer is currently in “passively trying for a baby” mode. </summary>
        /// <param name="farmer">The farmer to check.</param>
        bool IsTryingForBaby(Farmer farmer);

        /// <summary> Get the current pregnancy chance percentage (0‑100) for the farmer, based on the active mode. </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <param name="isPlayerPlayer">True for PlayerxPlayer couples, false for PlayerxNPC couples.</param>
        int GetCurrentPregnancyChance(Farmer farmer, bool isPlayerPlayer);

        /// <summary> See if today is within the farmer’s fertile window (Cycle mode only). If you’re not in Cycle mode, this always returns false. </summary>
        /// <param name="farmer">The farmer to check.</param>
        bool IsInFertileWindow(Farmer farmer);

        #endregion

        #region Fertility Cycle Info

        /// <summary> Get the fertile window days for a farmer (Cycle mode only). </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <returns>Tuple of (startDay, endDay) for the fertile window, or null if not in Cycle mode/cycle not initialized.</returns>
        (int start, int end)? GetFertileWindow(Farmer farmer);

        /// <summary> Get the fertile window days for an NPC spouse (Cycle mode only, and only for married NPCs that can get pregnant with a farmer spouse). </summary>
        /// <param name="spouse">The NPC spouse to check.</param>
        /// <returns>Tuple of (startDay, endDay) for the fertile window, or null if not applicable or not in Cycle mode.</returns>
        (int start, int end)? GetNpcFertileWindow(NPC spouse);

        #endregion

        #region Farmer State Queries

        /// <summary>
        /// See if the farmer can receive pregnancy questions.
        /// For PlayerxPlayer couples, both players must have this enabled for questions to appear.
        /// </summary>
        /// <param name="farmer">The farmer to check.</param>
        bool GetFarmerCanReceiveQuestions(Farmer farmer);

        /// <summary>
        /// See if pregnancies with this farmer are possible.
        /// For PlayerxPlayer couples, both players must have this enabled for pregnancy to occur.
        /// </summary>
        /// <param name="farmer">The farmer to check.</param>
        bool GetPregnanciesWithFarmerPossible(Farmer farmer);

        /// <summary> Get the current pregnancy mode (in multiplayer, this is the host’s setting). </summary>
        /// <returns>Pregnancy Mode as a string: "NormalRng", "Incremental", or "Cycle".</returns>
        string GetPregnancyMode();

        /// <summary> Get the minimum heart level (0‑14) required for pregnancy questions to appear. </summary>
        /// <param name="farmer">The farmer to check, or <c>null</c> for the current farmer.</param>
        int GetMinHeartsForPregnancy(Farmer? farmer = null);

        /// <summary> Get tonight’s pregnancy question chance as a decimal (0.0 to 1.0). </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <param name="isPlayerPlayer">True for PlayerxPlayer couples, false for PlayerxNPC couples.</param>
        double GetCurrentAskChance(Farmer farmer, bool isPlayerPlayer);

        #endregion

        #region Pregnancy Status

        /// <summary> See if a farmer is currently pregnant. </summary>
        /// <param name="farmer">The farmer to check.</param>
        bool IsPregnant(Farmer farmer);

        /// <summary> See if a farmer is pregnant with a specific partner. </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <param name="partnerName">The name of the partner (NPC name or player name).</param>
        bool IsPregnantWith(Farmer farmer, string partnerName);

        /// <summary> See if an NPC is currently pregnant. </summary>
        /// <param name="npc">The NPC to check.</param>
        /// <returns>True if the NPC is pregnant, false otherwise.</returns>
        bool IsNpcPregnant(NPC npc);

        /// <summary> Get detailed pregnancy information for a farmer. </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <param name="partnerName">Optional partner name (NPC or player) to filter by. Use <c>null</c> to ignore.</param>
        /// <returns>Pregnancy info containing partner name, days pregnant, and days until birth; or null if not pregnant.</returns>
        PregnancyInfo? GetPregnancyInfo(Farmer farmer, string? partnerName = null);

        /// <summary> Get detailed pregnancy information for an NPC. </summary>
        /// <param name="npc">The NPC to check.</param>
        /// <returns>Pregnancy info containing partner (farmer) name, days pregnant, and days until birth; or null if not pregnant.</returns>
        PregnancyInfo? GetNpcPregnancyInfo(NPC npc);

        /// <summary> Get the number of days a farmer has been pregnant. </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <returns>The number of days pregnant (0-14), or -1 if not pregnant.</returns>
        int GetDaysPregnant(Farmer farmer);

        /// <summary> Get the number of days until a farmer’s baby is born. </summary>
        /// <param name="farmer">The farmer to check.</param>
        /// <returns>The number of days until birth (0-14), or -1 if not pregnant.</returns>
        int GetDaysUntilBirth(Farmer farmer);

        #endregion

        #region Configuration Settings

        /// <summary> See if pregnancy questions are enabled for roommates. </summary>
        /// <param name="farmer">The farmer to check, or <c>null</c> for the current farmer.</param>
        bool GetEnableQuestionsForRoommates(Farmer? farmer = null);

        /// <summary> See if pregnancies are allowed for roommates. </summary>
        /// <param name="farmer">The farmer to check, or <c>null</c> for the current farmer.</param>
        bool GetAllowRoommatePregnancies(Farmer? farmer = null);

        /// <summary> Get the current adoption spouse question mode. </summary>
        /// <param name="farmer">The farmer to check, or <c>null</c> for the current farmer.</param>
        /// <returns>The mode as a string: "Vanilla", "OverwriteAdoptionDialogue", "Additional", or "AllowPregnancies".</returns>
        string GetAdoptionSpouseQuestionMode(Farmer? farmer = null);

        /// <summary> Get the current pregnancy choice setting. </summary>
        /// <param name="farmer">The farmer to check, or <c>null</c> for the current farmer.</param>
        /// <returns>The setting as a string: "None", "VanillaBehavior", "SpousePregnant", "PlayerPregnant", or "AlwaysAdopt".</returns>
        string GetPregnancyChoiceSetting(Farmer? farmer = null);

        /// <summary> Get the impossible‑pairing target who becomes pregnant in “impossible” pairings (same‑sex or special spouse types). </summary>
        /// <param name="farmer">The farmer to check, or <c>null</c> for the current farmer.</param>
        /// <returns>The target as a string: "Farmer" or "Partner".</returns>
        string GetImpossiblePairingTarget(Farmer? farmer = null);

        /// <summary> Clear any scheduled questions for tonight. This is host‑only and requires a savefile to be loaded. </summary>
        void ClearScheduledQuestions();

        #endregion
    }
}
