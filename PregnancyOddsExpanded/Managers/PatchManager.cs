using System;
using System.Reflection;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Events;
using PregnancyOddsExpanded.Infrastructure;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded
{
internal sealed class PatchManager : ModManagerBase
{
        internal PatchManager(ModEntry mod)
            : base(mod)
        {
        }

        internal void ApplyHarmonyPatches()
        {
            Harmony harmony = new Harmony(ModId);
            int prio = Mod.Pregnancy.HasSurprisePregnancy ? Priority.Last : Priority.Normal;

            harmony.Patch(
                original: AccessTools.Method(typeof(QuestionEvent), "answerPregnancyQuestion",
                    new[] { typeof(Farmer), typeof(string) }),
                prefix: new HarmonyMethod(typeof(PatchManager), nameof(Pre_AnswerPregnancyQuestion)) { priority = prio }
            );

            harmony.Patch(
                original: AccessTools.Method(typeof(QuestionEvent), "answerPlayerPregnancyQuestion",
                    new[] { typeof(Farmer), typeof(string) }),
                prefix: new HarmonyMethod(typeof(PatchManager), nameof(Pre_AnswerPlayerPregnancyQuestion))
                    { priority = prio }
            );

            if (!Mod.Pregnancy.HasSurprisePregnancy && !Mod.Pregnancy.HasGenderNeutralityMod && !Mod.Pregnancy.HasHaveMoreKids)
            {
                int pickEventPriority = Mod.Pregnancy.HasPlannedParenthood ? Priority.Low : Priority.Normal;
                if (Mod.Pregnancy.HasFreeLove || Mod.Pregnancy.HasPolyamorySweetLove)
                    pickEventPriority = Priority.Low;

                harmony.Patch(
                    original: AccessTools.Method(typeof(Utility), nameof(Utility.pickPersonalFarmEvent)),
                    postfix: new HarmonyMethod(typeof(PatchManager), nameof(Post_PickPersonalFarmEvent))
                        { priority = pickEventPriority }
                );

                MethodInfo? pickPersonalFarmEventWithFarmer = AccessTools.Method(
                    typeof(Utility), nameof(Utility.pickPersonalFarmEvent), new[] { typeof(Farmer) }
                );
                if (pickPersonalFarmEventWithFarmer != null)
                {
                    harmony.Patch(
                        original: pickPersonalFarmEventWithFarmer,
                        postfix: new HarmonyMethod(typeof(PatchManager), nameof(Post_PickPersonalFarmEventForFarmer))
                            { priority = pickEventPriority }
                    );
                }
            }

            TryPatchModPregnancyMethod(harmony, "aedenthorn.FreeLove", "FreeLove.ModEntry",
                nameof(Pre_FreeLove_AnswerPregnancyQuestion), "FreeLove");
            TryPatchModPregnancyMethod(harmony, "ApryllForever.PolyamorySweetLove", "PolyamorySweetLove.ModEntry",
                nameof(Pre_PAS_AnswerPregnancyQuestion), "Polyamory Sweet Love");

            harmony.Patch(
                original: AccessTools.Method(typeof(QuestionEvent), nameof(QuestionEvent.setUp)),
                prefix: new HarmonyMethod(typeof(PatchManager), nameof(Pre_QuestionEvent_setUp))
                    { priority = Priority.First }
            );
        }

        private void TryPatchModPregnancyMethod(Harmony harmony, string modId, string typeName,
            string prefixMethodName, string modDisplayName)
        {
            if (!Helper.ModRegistry.IsLoaded(modId))
                return;

            try
            {
                Type? t = AccessTools.TypeByName(typeName);
                if (t == null)
                    return;

                MethodInfo? m =
                    AccessTools.Method(t, "answerPregnancyQuestion", new[] { typeof(Farmer), typeof(string) })
                    ?? AccessTools.Method(t, "answerPregnancyQuestion",
                        new[] { typeof(Farmer), typeof(string).MakeByRefType() })
                    ?? AccessTools.Method(t, "answerPregnancyQuestion");

                if (m != null)
                    harmony.Patch(m,
                        prefix: new HarmonyMethod(typeof(PatchManager), prefixMethodName) { priority = Priority.High });
            }
            catch (Exception ex)
            {
                this.LogDebuggingInfo($"{modDisplayName} patch failed: {ex.Message}");
            }
        }
    private static bool IsYes(string? answer)
        => string.Equals(answer, "Yes", StringComparison.Ordinal);

    private static void ForceNo(ref string answer)
        => answer = "Not";

    private static void ApplyOdds(Farmer who, ref string answer, bool isPlayerPlayer)
    {
        if (who == null) return;
        var pregnancy = ModEntry.context.Pregnancy;
        if (pregnancy.ShouldSkipDueToPregnancyChoice(who)) return;

        var config = pregnancy.GetConfig(who);
        var state = pregnancy.GetOrCreateState(who);
        var adoptionMode = pregnancy.GetEffectiveAdoptionSpouseQuestionMode(who);

        pregnancy.LogDebugQuestionInfo(who, answer, isPlayerPlayer, "AnswerReceived");
        pregnancy.RecordQuestionAsked(who, isPlayerPlayer);

        bool oddsEnabled = isPlayerPlayer
            ? config.EnablePregnancyOddsForPlayerPlayer
            : config.EnablePregnancyOddsForPlayerNPC;

        if (!oddsEnabled) return;
            if (config.AllowSurpriseQuestions && pregnancy.HasAnyExistingPregnancy(who))
            {
                Log.Debug($"Surprise mode: {who.Name} already pregnant, question was without a roll");
                ForceNo(ref answer);
                return;
            }

            if (!IsYes(answer))
            {
                if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state != null && state.IsTryingForBaby)
                    pregnancy.StopTrying(who, state, "Player said no");

                string? partnerName = isPlayerPlayer
                    ? (pregnancy.IsPlayerPlayerCouple(who, out var ps) ? ps?.Name : null)
                    : pregnancy.TryGetSpouse(who)?.Name;
                pregnancy.RecordQuestionHistory(who, partnerName, isPlayerPlayer,
                    hadPregnancyChance: false, pregnancyChancePercent: null, wasSuccessful: false, answeredYes: false);
                return;
            }

            if (!pregnancy.ShouldApplyOdds()) return;

            if (!isPlayerPlayer && !pregnancy.HasRequiredHearts(who))
            {
                ForceNo(ref answer);
                return;
            }

            if (!isPlayerPlayer && !config.AllowQuestionAtMaxChildren &&
                who.getChildrenCount() >= pregnancy.GetMaxChildren())
            {
                ForceNo(ref answer);
                return;
            }

            if (isPlayerPlayer)
            {
                if (pregnancy.IsPlayerPlayerCouple(who, out var playerSpouse) && playerSpouse != null)
                {
                    if (!pregnancy.CanPregnancyOccurBetweenFarmers(who, playerSpouse))
                        return;

                    if (!pregnancy.BothPlayersAllowPregnancies(who, playerSpouse))
                    {
                        ForceNo(ref answer);
                        return;
                    }
                }
            }
            else
            {
                var spouse = pregnancy.ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                spouse ??= pregnancy.TryGetSpouse(who);

                bool isRoommate = spouse != null && who.isRoommate(spouse.Name);
                if (isRoommate && !pregnancy.GetEffectiveEnableQuestionsForRoommates(who))
                    return;

                bool isAdoptionSpouse = spouse != null && spouse.isAdoptionSpouse();
                bool adoptionQuestionModeEnabled = adoptionMode != AdoptionSpouseQuestionMode.Vanilla;
                if (isAdoptionSpouse && !pregnancy.ShouldAllowPregnancyForAdoptionSpouse(who) && !adoptionQuestionModeEnabled)
                    return;

                if (!isRoommate && !(isAdoptionSpouse && adoptionQuestionModeEnabled && !pregnancy.ShouldAllowPregnancyForAdoptionSpouse(who)))
                {
                    if (spouse != null)
                    {
                        if (!pregnancy.ArePregnanciesWithFarmerPossible(who))
                        {
                            ForceNo(ref answer);
                            return;
                        }

                        if (!pregnancy.CanPregnancyOccurBetweenFarmerAndNpc(who, spouse))
                            return;
                    }
                }
            }

            if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state != null)
            {
                if (!state.IsTryingForBaby)
                {
                    pregnancy.StartTrying(who, state);
                    ForceNo(ref answer);
                }
                else
                {
                    pregnancy.RecordConfirmAsk(who, state);
                    ForceNo(ref answer);
                }

                return;
            }

            var resolvedSpouse = !isPlayerPlayer ? pregnancy.ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false) : null;
            string? historyPartnerName = isPlayerPlayer
                ? (pregnancy.IsPlayerPlayerCouple(who, out var historySpouse) ? historySpouse?.Name : null)
                : resolvedSpouse?.Name ?? pregnancy.TryGetSpouse(who)?.Name;

            if (!isPlayerPlayer)
            {
                var spouse = resolvedSpouse ?? pregnancy.TryGetSpouse(who);

                bool isRoommate = spouse != null && who.isRoommate(spouse.Name);
                bool allowRoommatePregnancies = isRoommate && pregnancy.GetEffectiveAllowRoommatePregnancies(who);
                if (isRoommate && !allowRoommatePregnancies)
                {
                    Log.Debug($"Roommate question-only mode: no pregnancy roll for {who.Name} with roommate {spouse?.Name ?? "unknown"}.");
                    ForceNo(ref answer);
                    return;
                }

                if (spouse != null && spouse.isAdoptionSpouse() &&
                    adoptionMode == AdoptionSpouseQuestionMode.OverwriteAdoptionDialogue &&
                    !pregnancy.ShouldAllowPregnancyForAdoptionSpouse(who))
                {
                    Log.Debug($"Adoption spouse overwrite mode: no pregnancy roll for {who.Name} with {spouse.Name}.");
                    ForceNo(ref answer);
                    return;
                }
            }

            int pregSuccessPercent = Math.Clamp(pregnancy.GetPregnancySuccessPercent(who, isPlayerPlayer), 0, 100);

            double roll = Game1.random.NextDouble();
            bool success = roll <= pregSuccessPercent / 100.0;

            pregnancy.LogDebugRoll(who, isPlayerPlayer, pregSuccessPercent, roll, success);
            pregnancy.AfterRoll(who, isPlayerPlayer, success);

            pregnancy.RecordQuestionHistory(who, historyPartnerName, isPlayerPlayer,
                hadPregnancyChance: true, pregnancyChancePercent: pregSuccessPercent, wasSuccessful: success, answeredYes: true);

            if (!success) ForceNo(ref answer);
        }

        private static void ApplyOddsNpc(Farmer who, ref string answer)
            => ApplyOdds(who, ref answer, isPlayerPlayer: false);

        private static void ApplyOddsPlayerPlayer(Farmer who, ref string answer)
            => ApplyOdds(who, ref answer, isPlayerPlayer: true);

        private static void Post_PickPersonalFarmEvent(ref FarmEvent __result)
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return;

            Farmer who = Game1.player;

            var pregnancy = ModEntry.context.Pregnancy;
            if (!Context.IsMainPlayer && !ModEntry.context.Multiplayer.CanApplyClientGameplayOverrides("Post_PickPersonalFarmEvent"))
                return;
            var config = pregnancy.GetConfig(who);
            if (!config.EnableMod) return;

            if (ModEntry.context.Integrations.PlannedParenthoodApi != null && TryCheckPlannedParenthoodPartner()) return;

            bool isPlayerPlayer = pregnancy.IsPlayerPlayerCouple(who, out _);
            bool hasNpcSpouse = pregnancy.GetAllSpouses(who).Count > 0;
            if (!isPlayerPlayer && !hasNpcSpouse) return;

            bool isVanillaPregnancyQuestion =
                __result is QuestionEvent qe && TryGetWhichQuestion(qe, out int wq) && wq is 1 or 3;

            if (!isPlayerPlayer && !config.FarmerCanReceiveQuestions)
            {
                if (isVanillaPregnancyQuestion) __result = null!;
                return;
            }

            var state = pregnancy.GetOrCreateState(who);
            if (state == null) return;

            bool isSurpriseMode = config.AllowSurpriseQuestions && pregnancy.HasAnyExistingPregnancy(who);

            if (pregnancy.HasAnyExistingPregnancy(who) && !config.AllowSurpriseQuestions)
            {
                if (isVanillaPregnancyQuestion) __result = null!;
                return;
            }
            if (!isSurpriseMode && !pregnancy.CanPregnancyAttemptOccur(who, isPlayerPlayer))
            {
                if (isVanillaPregnancyQuestion) __result = null!;
                return;
            }

            if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state.IsTryingForBaby)
            {
                if (isVanillaPregnancyQuestion && !pregnancy.ShouldAskConfirmStillTrying(who, state))
                    __result = null!;
                return;
            }
            if (isSurpriseMode)
            {
                if (!isVanillaPregnancyQuestion)
                    __result = new QuestionEvent(isPlayerPlayer ? 3 : 1);
                return;
            }

            bool forceCycleAsk = ComputeForceCycleAsk(who, state, isPlayerPlayer);

            if (isVanillaPregnancyQuestion)
            {
                if (forceCycleAsk) return;

                double chance = pregnancy.ComputeAskChanceToday(who, state, isPlayerPlayer);
                if (Game1.random.NextDouble() > chance) __result = null!;
            }
            else if (__result == null || __result is not QuestionEvent)
            {
                if (forceCycleAsk || Game1.random.NextDouble() <=
                    pregnancy.ComputeAskChanceToday(who, state, isPlayerPlayer))
                    __result = new QuestionEvent(isPlayerPlayer ? 3 : 1);
            }
        }

        private static void Post_PickPersonalFarmEventForFarmer(Farmer who, ref FarmEvent __result)
        {
            if (!Context.IsWorldReady || who == null) return;

            var pregnancy = ModEntry.context.Pregnancy;
            if (!Context.IsMainPlayer && !ModEntry.context.Multiplayer.CanApplyClientGameplayOverrides("Post_PickPersonalFarmEventForFarmer"))
                return;

            var config = pregnancy.GetConfig(who);
            if (!config.EnableMod) return;

            if (ModEntry.context.Integrations.PlannedParenthoodApi != null && TryCheckPlannedParenthoodPartner(who.Name)) return;

            int? whichQuestion = __result is QuestionEvent qe0 && TryGetWhichQuestion(qe0, out int wq) ? wq : null;

            bool isPlayerPlayer = pregnancy.IsPlayerPlayerCouple(who, out _);
            bool hasNpcSpouse = pregnancy.GetAllSpouses(who).Count > 0;
            if (!isPlayerPlayer && !hasNpcSpouse) return;

            bool isVanillaPregnancyQuestion = whichQuestion is 1 or 3;

            if (!isPlayerPlayer && !config.FarmerCanReceiveQuestions)
            {
                if (isVanillaPregnancyQuestion) __result = null!;
                return;
            }

            var state = pregnancy.GetOrCreateState(who);
            if (state == null) return;

            bool isSurpriseMode = config.AllowSurpriseQuestions && pregnancy.HasAnyExistingPregnancy(who);

            if (pregnancy.HasAnyExistingPregnancy(who) && !config.AllowSurpriseQuestions)
            {
                if (isVanillaPregnancyQuestion) __result = null!;
                return;
            }
            if (!isSurpriseMode && !pregnancy.CanPregnancyAttemptOccur(who, isPlayerPlayer))
            {
                if (isVanillaPregnancyQuestion) __result = null!;
                return;
            }

            if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state.IsTryingForBaby)
            {
                if (isVanillaPregnancyQuestion && !pregnancy.ShouldAskConfirmStillTrying(who, state))
                    __result = null!;
                return;
            }
            if (isSurpriseMode)
            {
                if (!isVanillaPregnancyQuestion)
                    __result = new QuestionEvent(isPlayerPlayer ? 3 : 1);
                return;
            }

            bool forceCycleAsk = ComputeForceCycleAsk(who, state, isPlayerPlayer);

            if (isVanillaPregnancyQuestion)
            {
                if (forceCycleAsk) return;

                double chance = Math.Clamp(pregnancy.ComputeAskChanceToday(who, state, isPlayerPlayer), 0d, 1d);
                if (Game1.random.NextDouble() > chance) __result = null!;
                return;
            }

            if (__result != null) return;

            bool shouldSchedule = forceCycleAsk || ShouldScheduleByChance(who, state, isPlayerPlayer);
            if (!shouldSchedule) return;

            __result = new QuestionEvent(isPlayerPlayer ? 3 : 1);
        }

        private static bool TryGetWhichQuestion(QuestionEvent ev, out int which)
        {
            try
            {
                which = ModEntry.context.Helper.Reflection.GetField<int>(ev, "whichQuestion").GetValue();
                return true;
            }
            catch (Exception ex)
            {
                which = -1;
                Log.Warn($"QuestionEvent read failed: {ex.Message}");
                return false;
            }
        }

        private static bool TryCheckPlannedParenthoodPartner(string? farmerName = null)
        {
            try
            {
                return !string.IsNullOrEmpty(ModEntry.context.Pregnancy.GetPlannedParenthoodPartnerForToday());
            }
            catch (Exception ex)
            {
                Log.Warn($"PlannedParenthood check failed: {ex.Message}");
                return false;
            }
        }

        private static bool ComputeForceCycleAsk(Farmer who, FarmerPregnancyState state, bool isPlayerPlayer)
        {
            var pregnancy = ModEntry.context.Pregnancy;
            if (pregnancy.GetConfig(who).Mode != PregnancyMode.Cycle) return false;

            bool farmerCanImpregnate = pregnancy.CanFarmerGetOthersPregnant(who);
            if (!isPlayerPlayer && farmerCanImpregnate)
            {
                var spouse = pregnancy.ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                if (spouse != null && spouse.Gender != Gender.Male && !spouse.isAdoptionSpouse())
                {
                    var npcState = pregnancy.GetOrCreateNpcState(spouse);
                    pregnancy.EnsureNpcCycleInitializedForSeason(spouse, npcState);
                    bool inWindow = pregnancy.IsTodayInNpcFertileWindow(npcState);
                    return inWindow && (npcState.LastCycleFertileAskYear != Game1.year);
                }
            }

            bool inFertileWindow = pregnancy.IsTodayInFertileWindow(who, state);
            return inFertileWindow && pregnancy.ShouldForceCycleAskThisYear(who, state);
        }

        private static bool ShouldScheduleByChance(Farmer who, FarmerPregnancyState state, bool isPlayerPlayer)
        {
            double chance = Math.Clamp(ModEntry.context.Pregnancy.ComputeAskChanceToday(who, state, isPlayerPlayer), 0d, 1d);
            return chance > 0 && Game1.random.NextDouble() <= chance;
        }

        private static void Pre_AnswerPregnancyQuestion(Farmer who, ref string answer)
            => ApplyOddsNpc(who, ref answer);

        private static void Pre_AnswerPlayerPregnancyQuestion(Farmer who, ref string answer)
            => ApplyOddsPlayerPlayer(who, ref answer);

        private static bool Pre_FreeLove_AnswerPregnancyQuestion(Farmer who, string answer)
        {
            string modifiedAnswer = answer;
            ApplyOddsNpc(who, ref modifiedAnswer);
            return !(modifiedAnswer == "Not" && answer == "Yes");
        }

        private static bool Pre_PAS_AnswerPregnancyQuestion(Farmer who, string answer)
        {
            string modifiedAnswer = answer;
            ApplyOddsNpc(who, ref modifiedAnswer);
            return !(modifiedAnswer == "Not" && answer == "Yes");
        }

        private static bool Pre_QuestionEvent_setUp(QuestionEvent __instance, ref bool __result, int ___whichQuestion)
        {
            if (___whichQuestion is not (1 or 3)) return true;
            var pregnancy = ModEntry.context.Pregnancy;
            if (pregnancy.HasGenderNeutralityMod || pregnancy.HasSurprisePregnancy) return true;

            bool isPlayerPlayer = ___whichQuestion == 3;
            bool isConfirmation = pregnancy.IsConfirmationQuestion;
            pregnancy.IsConfirmationQuestion = false;
            ModEntry.context.Multiplayer.ClearPendingFarmhandQuestionOverride("QuestionEvent.setUp triggered");

            if (!isPlayerPlayer && pregnancy.GetAllSpouses(Game1.player).Count == 0)
            {
                __result = true;
                return false;
            }

            var config = pregnancy.GetConfig(Game1.player);
            var adoptionMode = pregnancy.GetEffectiveAdoptionSpouseQuestionMode(Game1.player);

            var state = pregnancy.GetOrCreateState(Game1.player);
            NPC? selectedSpouse = pregnancy.ResolveNpcPartnerForTonight(Game1.player, state, notifyFreeLove: false);
            string selectedSpouseName = selectedSpouse?.Name ?? "unknown";

            if (!isPlayerPlayer && adoptionMode == AdoptionSpouseQuestionMode.Additional)
            {
                if (selectedSpouse != null && selectedSpouse.isAdoptionSpouse() && !pregnancy.ShouldAllowPregnancyForAdoptionSpouse(Game1.player))
                {
                    if (!config.AllowQuestionAtMaxChildren && Game1.player.getChildrenCount() >= pregnancy.GetMaxChildren())
                    {
                        __result = true;
                        return false;
                    }

                    bool hasCustomQuestions = config.QuestionModePlayerNPC == SimpleQuestionMode.Custom &&
                                              pregnancy.HasAnyEnabledCustomQuestions(false, Game1.player);


                    bool useVanillaAdoption = state != null && state.SelectedSpouseDay == Game1.Date.TotalDays
                        ? state.ShouldAskAdoptionQuestion
                        : Game1.random.NextDouble() < 0.5;

                    if (useVanillaAdoption || !hasCustomQuestions)
                    {
                        Log.Debug($"Additional mode: showing vanilla adoption question for {Game1.player.Name} with {selectedSpouseName}.");

                        string questionText = Game1.content.LoadString("Strings\\Events:HaveBabyQuestion_Adoption", Game1.player.Name);
                        Response[] answerChoices =
                        {
                            new("Yes", Game1.content.LoadString("Strings\\Events:HaveBabyAnswer_Yes")),
                            new("Not", Game1.content.LoadString("Strings\\Events:HaveBabyAnswer_No"))
                        };
                        Game1.currentLocation.createQuestionDialogue(questionText, answerChoices,
                            ModEntry.context.Patches.AnswerPregnancyQuestionWrapper, selectedSpouse);
                        Game1.messagePause = true;
                        __result = false;
                        return false;
                    }
                    else
                    {

                        Log.Debug($"Additional mode: showing custom question for {Game1.player.Name} with {selectedSpouseName}.");
                    }
                }
            }


            if (!isPlayerPlayer && adoptionMode == AdoptionSpouseQuestionMode.OverwriteAdoptionDialogue)
            {
                if (selectedSpouse != null && selectedSpouse.isAdoptionSpouse() && !pregnancy.ShouldAllowPregnancyForAdoptionSpouse(Game1.player))
                {
                    bool hasCustomQuestions = config.QuestionModePlayerNPC == SimpleQuestionMode.Custom &&
                                              pregnancy.HasAnyEnabledCustomQuestions(false, Game1.player);
                    if (!hasCustomQuestions)
                    {
                        __result = true;
                        return false;
                    }
                    Log.Debug($"Overwrite mode: showing custom question for {Game1.player.Name} with {selectedSpouseName}.");
                }
            }

            var questionMode = isPlayerPlayer ? config.QuestionModePlayerPlayer : config.QuestionModePlayerNPC;
            string? confirmationText = isConfirmation
                ? (isPlayerPlayer ? config.StillTryingQuestionPlayer : config.StillTryingQuestionNPC)
                : null;

            bool otherModsIntercepting = pregnancy.HasFreeLove || pregnancy.HasPlannedParenthood || pregnancy.HasPolyamorySweetLove;
            if (questionMode == SimpleQuestionMode.Vanilla && string.IsNullOrWhiteSpace(confirmationText) && !otherModsIntercepting)
                return true;

            try
            {
                Farmer? playerSpouse = null;
                if (isPlayerPlayer && (!pregnancy.IsPlayerPlayerCouple(Game1.player, out playerSpouse) ||
                                       playerSpouse == null))
                    return true;

                string questionText = GetQuestionText(isPlayerPlayer, isConfirmation, confirmationText, questionMode,
                    playerSpouse);

                Response[] answerChoices =
                {
                    new("Yes", Game1.content.LoadString("Strings\\Events:HaveBabyAnswer_Yes")),
                    new("Not", Game1.content.LoadString("Strings\\Events:HaveBabyAnswer_No"))
                };

                if (isPlayerPlayer)
                    Game1.currentLocation.createQuestionDialogue(questionText, answerChoices,
                        ModEntry.context.Patches.AnswerPlayerPregnancyQuestionWrapper);
                else
                {
                    NPC spouse = selectedSpouse ?? Game1.RequireCharacter(Game1.player.spouse);

                    Game1.currentLocation.createQuestionDialogue(questionText, answerChoices,
                        ModEntry.context.Patches.AnswerPregnancyQuestionWrapper, spouse);
                }

                Game1.messagePause = true;
                __result = false;
                return false;
            }
            catch (Exception ex)
            {
                Log.Warn($"QuestionEvent setup failed: {ex.Message}");
                return true;
            }
        }

        private static string GetQuestionText(bool isPlayerPlayer, bool isConfirmation, string? confirmationText,
            SimpleQuestionMode questionMode, Farmer? playerSpouse)
        {
            var pregnancy = ModEntry.context.Pregnancy;
            string slotType = isPlayerPlayer ? "PlayerQuestions" : "NpcQuestions";

            if (isConfirmation && !string.IsNullOrWhiteSpace(confirmationText))
            {
                string formatted;
                if (isPlayerPlayer)
                {
                    if (pregnancy.TryFormatQuestionText(confirmationText, new object[] { playerSpouse!.displayName },
                            $"{slotType} confirmation", out formatted, out _))
                    {
                        return ApplySpouseNamePrefixIfNeeded(formatted, isPlayerPlayer, playerSpouse);
                    }
                }
                else
                {
                    if (pregnancy.TryFormatQuestionText(confirmationText, new object[] { Game1.player.Name },
                            $"{slotType} confirmation", out formatted, out _))
                    {
                        return ApplySpouseNamePrefixIfNeeded(formatted, isPlayerPlayer);
                    }
                }
                Log.Warn("Confirmation text formatting failed, using vanilla question.");
            }

            if (questionMode == SimpleQuestionMode.Custom)
            {
                var (slotIndex, selectedText) = pregnancy.SelectQuestionSlot(isPlayerPlayer, Game1.player);
                if (!string.IsNullOrWhiteSpace(selectedText))
                {
                    string formatted;
                    string contextLabel = $"{slotType}[{slotIndex}]";

                    if (isPlayerPlayer)
                    {
                        if (pregnancy.TryFormatQuestionText(selectedText, new object[] { playerSpouse!.displayName },
                                contextLabel, out formatted, out var error))
                        {
                            return ApplySpouseNamePrefixIfNeeded(formatted, isPlayerPlayer, playerSpouse);
                        }
                        Log.Warn($"[{contextLabel}] Format failed: {error}. Using vanilla question.");
                    }
                    else
                    {
                        if (pregnancy.TryFormatQuestionText(selectedText, new object[] { Game1.player.Name },
                                contextLabel, out formatted, out var error))
                        {
                            return ApplySpouseNamePrefixIfNeeded(formatted, isPlayerPlayer);
                        }
                        Log.Warn($"[{contextLabel}] Format failed: {error}. Using vanilla question.");
                    }
                }
            }

            var pregnancyChoiceMode = pregnancy.GetEffectivePregnancyChoiceMode(Game1.player);
            bool usePregnancyStrings = pregnancy.HasPregnancyChoice &&
                                       (pregnancyChoiceMode == PregnancyChoiceMode.SpousePregnant ||
                                        pregnancyChoiceMode == PregnancyChoiceMode.PlayerPregnant);

            if (isPlayerPlayer)
            {
                bool differentGenders = playerSpouse!.IsMale != Game1.player.IsMale;
                return (differentGenders || usePregnancyStrings)
                    ? Game1.content.LoadString("Strings\\Events:HavePlayerBabyQuestion", playerSpouse.displayName)
                    : Game1.content.LoadString("Strings\\Events:HavePlayerBabyQuestion_Adoption",
                        playerSpouse.displayName);
            }
            else
            {
                var state = pregnancy.GetOrCreateState(Game1.player);
                NPC spouse = pregnancy.ResolveNpcPartnerForTonight(Game1.player, state, notifyFreeLove: false) ??
                             Game1.RequireCharacter(Game1.player.spouse);
                bool useAdoptionString = spouse.isAdoptionSpouse() && !usePregnancyStrings;
                string path = useAdoptionString
                    ? "Strings\\Events:HaveBabyQuestion_Adoption"
                    : "Strings\\Events:HaveBabyQuestion";
                return Game1.content.LoadString(path, Game1.player.Name);
            }
        }


        private static bool ShouldApplySpouseNamePrefix(bool isPlayerPlayer)
        {
            var pregnancy = ModEntry.context.Pregnancy;
            if (pregnancy.HasHaveMoreKids)
                return false;


            if (!pregnancy.HasFreeLove && !pregnancy.HasPolyamorySweetLove && !pregnancy.HasPlannedParenthood)
                return false;

            var config = pregnancy.GetConfig(Game1.player);
            var questionMode = isPlayerPlayer ? config.QuestionModePlayerPlayer : config.QuestionModePlayerNPC;
            return questionMode == SimpleQuestionMode.Custom;
        }


        private static string ApplySpouseNamePrefixIfNeeded(string questionText, bool isPlayerPlayer, Farmer? playerSpouse = null)
        {
            if (!ShouldApplySpouseNamePrefix(isPlayerPlayer))
                return questionText;

            string? spouseName;

            if (isPlayerPlayer)
            {
                spouseName = playerSpouse?.displayName;
            }
            else
            {
                var state = ModEntry.context.Pregnancy.GetOrCreateState(Game1.player);
                NPC? spouse = ModEntry.context.Pregnancy.ResolveNpcPartnerForTonight(Game1.player, state, notifyFreeLove: false);
                spouseName = spouse?.displayName;
            }

            if (string.IsNullOrEmpty(spouseName))
                return questionText;


            return $"{spouseName}: {questionText}";
        }

        private void AnswerPregnancyQuestionWrapper(Farmer who, string answer)
        {
            string modifiedAnswer = answer;
            ApplyOddsNpc(who, ref modifiedAnswer);

            if (IsYes(modifiedAnswer))
            {
                WorldDate worldDate = new(Game1.Date) { TotalDays = Game1.Date.TotalDays + 14 };
                var state = ModEntry.context.Pregnancy.GetOrCreateState(who);
                var spouse = ModEntry.context.Pregnancy.ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                if (spouse != null && who.friendshipData.TryGetValue(spouse.Name, out var friendship) &&
                    friendship != null)
                {
                    friendship.NextBirthingDate = worldDate;

                    ModEntry.context.Pregnancy.NotifyOtherModsOfPregnantSpouse(spouse.Name);
                }
            }
        }

        private void AnswerPlayerPregnancyQuestionWrapper(Farmer who, string answer)
        {
            string modifiedAnswer = answer;
            ApplyOddsPlayerPlayer(who, ref modifiedAnswer);

            if (IsYes(modifiedAnswer))
            {
                var spouseId = Game1.player.team.GetSpouse(Game1.player.UniqueMultiplayerID);
                if (spouseId.HasValue)
                {
                    var receiver = Game1.GetPlayer(spouseId.Value);
                    receiver ??= Game1.MasterPlayer?.UniqueMultiplayerID == spouseId.Value ? Game1.MasterPlayer : null;
                    if (receiver != null)
                        Game1.player.team.SendProposal(receiver, ProposalType.Baby);
                }
            }
        }
    }
}
