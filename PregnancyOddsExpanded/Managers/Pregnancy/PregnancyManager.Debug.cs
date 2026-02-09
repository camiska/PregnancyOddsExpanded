using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using PregnancyOddsExpanded.Infrastructure;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded
{
internal sealed partial class PregnancyManager
{
    private const string StopTryingDescription =
        "Stops the current player from passively trying for a baby.";

    private const string StartTryingDescription =
        "Sets the current player to actively trying for a baby (passive mode).";

    private const string ShowFertilityDescription =
        "Displays fertility/cycle information for all eligible players and NPCs.";

    private void Command_StopTrying(string command, string[] args)
    {
        if (!TryGetPlayerAndState(out var player, out var state))
            return;

        if (GetHostSettings().TryingForBabyMode == TryingMode.AskAtNight)
        {
            Log.Info("You weren't trying for a baby. Nothing changed.");
            return;
        }

        if (state != null) StopTrying(player, state, "Console command");
            Log.Info($"Set {player.Name} to 'not passively trying' for a baby.");
        }

        private void Command_StartTrying(string command, string[] args)
        {
            if (!TryGetPlayerAndState(out var player, out var state))
                return;

            if (GetHostSettings().TryingForBabyMode == TryingMode.AskAtNight)
            {
                Log.Info("You were already trying for a baby. Nothing changed.");
                return;
            }

            if (state != null) StartTrying(player, state);
            Log.Info($"Set {player.Name} to 'passively trying' for a baby.");
        }

        private void Command_ShowFertility(string command, string[] args)
        {
            if (!Context.IsWorldReady)
            {
                Log.Error("load a save first.");
                return;
            }

            LogFertilityHeader();
            LogFarmersFertility();
            LogNpcSpousesFertility();
            Log.Info(" ");
        }

        private bool TryGetPlayerAndState(out Farmer player, out FarmerPregnancyState? state)
        {
            player = null!;
            state = null;

            if (!Context.IsWorldReady)
            {
                Log.Error("load a save first.");
                return false;
            }

            player = Game1.player;
            if (player == null)
            {
                Log.Error("No player found.");
                return false;
            }

            state = GetOrCreateState(player);
            if (state == null)
            {
                Log.Error("Could not access player state.");
                return false;
            }

            return true;
        }

        private void LogFertilityHeader()
        {
            Log.Info("* Pregnancy/Fertility Status *");
            Log.Info($"Mode: {GetHostSettings().Mode}");
            Log.Info($"Current Date: {Game1.currentSeason} {Game1.dayOfMonth}, Year {Game1.year}");
            Log.Info("");
        }

        private void LogFarmersFertility()
        {
            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer == null) continue;

                var state = GetOrCreateState(farmer);
                if (state == null || !CanFarmerBecomePregnant(farmer)) continue;

                LogFarmerFertilityInfo(farmer, state);
            }
        }

        private void LogFarmerFertilityInfo(Farmer farmer, FarmerPregnancyState state)
        {
            Log.Info($"* {farmer.Name} (Farmer) *");
            Log.Info($"Can Become Pregnant: {CanFarmerBecomePregnant(farmer)}");
            Log.Info($"Passively Trying for Baby: {state.IsTryingForBaby}");

            if (state.IsTryingForBaby)
            {
                string tryingStarted = state.TryingStartedSeason != null && state.TryingStartedYear != null
                    ? $"{state.TryingStartedSeason} Year {state.TryingStartedYear}"
                    : "Unknown";
                Log.Info($"Passively Trying Since: {tryingStarted}");
            }

            LogFarmerPregnancyStatus(farmer);

            LogFarmerPregnancyRequirements(farmer, state);

            LogFarmerModeSpecificInfo(farmer, state);

            LogTodaysComputedChance(farmer, state);

            Log.Info("");
        }

        private void LogFarmerPregnancyRequirements(Farmer farmer, FarmerPregnancyState state)
        {
            int currentHearts = GetCurrentSpouseHearts(farmer);
            int minHearts = GetEffectiveMinHeartsFromMods(farmer);
            bool heartsReached = currentHearts >= minHearts;
            Log.Info($"Hearts: {currentHearts} (min required: {minHearts}) - {(heartsReached ? "Met" : "not met")}");

            var farmhouse = Utility.getHomeOfFarmer(farmer);
            int houseLevel = farmhouse?.upgradeLevel ?? 0;
            int cribStyle = farmhouse?.cribStyle.Value ?? 0;
            int childCount = farmer.getChildrenCount();

            bool houseOk = houseLevel >= 2;
            bool cribOk = cribStyle > 0;
            int maxChildren = _hasHaveMoreKids ? 99 : 2;
            bool childLimitOk = childCount < maxChildren;

            Log.Info($"House Level: {houseLevel} (need 2) - {(houseOk ? "ok" : "not ok")}");
            Log.Info($"Crib: {(cribOk ? "Yes" : "No")} - {(cribOk ? "ok" : "not ok")}");
            Log.Info($"Children: {childCount}/{maxChildren} - {(childLimitOk ? "ok" : "at limit")}");

            var blockers = new List<string>();
            if (!heartsReached) blockers.Add($"Hearts below minimum ({currentHearts}/{minHearts})");
            if (!houseOk) blockers.Add($"House level {houseLevel} < 2");
            if (!cribOk) blockers.Add("No crib");
            if (!childLimitOk) blockers.Add($"At child limit ({childCount}/{maxChildren})");

            bool isPlayerPlayer = IsPlayerPlayerCouple(farmer, out _);
            bool alreadyPregnant = HasAnyExistingPregnancy(farmer);
            if (alreadyPregnant) blockers.Add("Already pregnant");

            if (blockers.Count > 0)
                Log.Info($"Blockers: {string.Join(", ", blockers)}");
            else
                Log.Info("Blockers: None - pregnancy possible!");
        }

        private void LogTodaysComputedChance(Farmer farmer, FarmerPregnancyState state)
        {
            bool isPlayerPlayer = IsPlayerPlayerCouple(farmer, out _);
            int pregnancyChance = GetPregnancySuccessPercent(farmer, isPlayerPlayer);
            double askChance = ComputeAskChanceToday(farmer, state, isPlayerPlayer);

            Log.Info($"Today's Pregnancy Success Chance: {pregnancyChance}%");
            Log.Info($"Today's Ask Chance: {askChance:P1}");
        }

        private void LogFarmerPregnancyStatus(Farmer farmer)
        {
            if (IsPlayerPlayerCouple(farmer, out var playerSpouse) && playerSpouse != null)
            {
                var spouseFriendship = farmer.GetSpouseFriendship();
                bool isPregnant = spouseFriendship?.NextBirthingDate != null;
                string pregnancyStatus = isPregnant ? $"Yes (Due: {spouseFriendship!.NextBirthingDate})" : "No";
                Log.Info($"Player Spouse: {playerSpouse.Name}");
                Log.Info($"Currently Pregnant: {pregnancyStatus}");
            }

            var allSpouses = GetAllSpouses(farmer);
            if (allSpouses.Count > 0)
            {
                foreach (var kvp in allSpouses)
                {
                    string spouseName = kvp.Key;
                    if (farmer.friendshipData.TryGetValue(spouseName, out var friendship) && friendship != null)
                    {
                        bool isPregnant = friendship.NextBirthingDate != null;
                        string pregnancyStatus = isPregnant ? $"Yes (Due: {friendship.NextBirthingDate})" : "No";
                        string spouseType = kvp.Value?.isAdoptionSpouse() == true ? "Adoption Spouse" :
                                           farmer.isRoommate(spouseName) ? "Roommate" : "NPC Spouse";
                        Log.Info($"{spouseType}: {spouseName}");
                        Log.Info($"Currently Pregnant: {pregnancyStatus}");
                    }
                }
            }
            else if (!string.IsNullOrEmpty(farmer.spouse))
            {

                if (farmer.friendshipData.TryGetValue(farmer.spouse, out var friendship) && friendship != null)
                {
                    bool isPregnant = friendship.NextBirthingDate != null;
                    string pregnancyStatus = isPregnant ? $"Yes (Due: {friendship.NextBirthingDate})" : "No";
                    Log.Info($"NPC Spouse: {farmer.spouse}");
                    Log.Info($"Currently Pregnant: {pregnancyStatus}");
                }
            }
        }

        private void LogFarmerModeSpecificInfo(Farmer farmer, FarmerPregnancyState state)
        {
            var hostSettings = GetHostSettings();
            switch (hostSettings.Mode)
            {
                case PregnancyMode.Cycle:
                    LogFarmerCycleInfo(farmer, state);
                    break;
                case PregnancyMode.Incremental:
                    int current = state.IncrementalCurrentPercent ?? hostSettings.IncrementalStartPercent;
                    Log.Info($"Current Incremental Chance: {current}%");
                    break;
                default:
                    Log.Info($"Base Chance: {hostSettings.NormalRngPercent}%");
                    break;
            }
        }

        private void LogFarmerCycleInfo(Farmer farmer, FarmerPregnancyState state)
        {
            if (state.CycleOvulationDay == null)
            {
                Log.Info("Cycle not initialized");
                return;
            }

            Log.Info($"Ovulation Day: {state.CycleOvulationDay}");
            Log.Info($"Cycle Season: {state.CycleSeason ?? "Not set"}");

            if (TryGetCycleWindow(farmer, state, out int fertileStart, out int fertileEnd))
            {
                Log.Info($"Fertile Window: Day {fertileStart} to {fertileEnd}");
                Log.Info($"In Fertile Window Today: {IsTodayInFertileWindow(farmer, state)}");
            }

            if (state.CycleFertileChancePercent != null)
                Log.Info($"Fertile Day Chance: {state.CycleFertileChancePercent}%");
        }

        private void LogNpcSpousesFertility()
        {
            var loggedPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer == null) continue;

                var spouses = GetAllSpouses(farmer);
                foreach (var npc in spouses.Values)
                {
                    if (npc == null) continue;
                    if (!CanNpcBecomePregnantWithFarmer(farmer, npc)) continue;

                    string key = $"{farmer.UniqueMultiplayerID}:{npc.Name}";
                    if (!loggedPairs.Add(key)) continue;

                    var npcState = GetOrCreateNpcState(npc);
                    if (GetHostSettings().Mode == PregnancyMode.Cycle)
                        EnsureNpcCycleInitializedForSeason(npc, npcState);

                    LogNpcFertilityInfo(npc, farmer, npcState);
                }
            }
        }

        private bool CanNpcBecomePregnantWithFarmer(Farmer farmer, NPC npc)
        {
            if (farmer == null || npc == null) return false;

            if (_hasPregnancyChoice && GetEffectivePregnancyChoiceMode(farmer) == PregnancyChoiceMode.AlwaysAdopt)
                return false;

            if (IsImpossiblePairingWithAllowedPregnancy(farmer, npc))
                return CanNpcBecomePregnantInImpossiblePairing(farmer, npc);

            if (npc.isAdoptionSpouse())
                return false;

            return CanFarmerGetOthersPregnant(farmer) && !IsNpcMale(npc);
        }

        private Farmer? FindFarmerMarriedTo(string npcName)
        {
            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer?.spouse == npcName)
                    return farmer;
            }
            return null;
        }

        private void LogNpcFertilityInfo(NPC npc, Farmer marriedTo, NpcCycleState state)
        {
            Log.Info($"* {npc.Name} (NPC Spouse) *");
            Log.Info($"Married to: {marriedTo.Name}");
            Log.Info("Can Become Pregnant: True");

            if (marriedTo.friendshipData.TryGetValue(npc.Name, out var friendship) && friendship != null)
            {
                bool isPregnant = friendship.NextBirthingDate != null;
                string pregnancyStatus = isPregnant ? $"Yes (Due: {friendship.NextBirthingDate})" : "No";
                Log.Info($"Currently Pregnant: {pregnancyStatus}");
            }

            if (GetHostSettings().Mode == PregnancyMode.Cycle)
                LogNpcCycleInfo(npc, state);

            Log.Info("");
        }

        private void LogNpcCycleInfo(NPC npc, NpcCycleState state)
        {
            if (state.CycleOvulationDay == null)
            {
                Log.Info("Cycle not initialized");
                return;
            }

            Log.Info($"Ovulation Day: {state.CycleOvulationDay}");
            Log.Info($"Cycle Season: {state.CycleSeason ?? "Not set"}");

            var (fertileStart, fertileEnd) = GetCycleWindow(state);
            Log.Info($"Fertile Window: Day {fertileStart} to {fertileEnd}");

            bool inWindow = Game1.dayOfMonth >= fertileStart && Game1.dayOfMonth <= fertileEnd
                                                             && state.CycleSeason == Game1.currentSeason;
            Log.Info($"In Fertile Window Today: {inWindow}");

            if (state.CycleFertileChancePercent != null)
                Log.Info($"Fertile Day Chance: {state.CycleFertileChancePercent}%");
        }

        internal void LogDebugInfo(Farmer? who, string context)
        {
            if (!Config.DebugMode || who == null) return;

            var state = GetOrCreateState(who);
            bool isPlayerPlayer = IsPlayerPlayerCouple(who, out var playerSpouse);
            bool hasNpcSpouse = !string.IsNullOrEmpty(who.spouse);
            NPC? resolvedNpcSpouse = !isPlayerPlayer ? ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false) : null;

            var lines = BuildDebugInfoLines(who, state, isPlayerPlayer, playerSpouse, hasNpcSpouse, resolvedNpcSpouse, context);
            foreach (var line in lines)
                Log.Info(line);
        }

        private List<string> BuildDebugInfoLines(Farmer? who, FarmerPregnancyState? state, bool isPlayerPlayer,
            Farmer? playerSpouse, bool hasNpcSpouse, NPC? resolvedNpcSpouse, string context)
        {
            if (who == null) return new List<string>();
            string npcSpouseNameForDisplay = resolvedNpcSpouse?.Name ?? who.spouse;

            var lines = new List<string>
            {
                "",
                "*********************************************",
                "",
                $"PREGNANCY ODDS DEBUG {context,-54}",
                "",
                "*********************************************",
                $"Date: {Game1.currentSeason} {Game1.dayOfMonth}, Year {Game1.year} (Total Days: {Game1.Date.TotalDays})",
                $"Farmer: {who.Name} (ID: {who.UniqueMultiplayerID})",
                $"Couple Type: {GetCoupleTypeDescription(isPlayerPlayer, playerSpouse, hasNpcSpouse, npcSpouseNameForDisplay)}",
                "",
                "INSTALLED MODS:",
                $"FreeLove: {_hasFreeLove}, PolyamorySweetLove: {_hasPolyamorySweetLove}",
                $"PlannedParenthood: {_hasPlannedParenthood}, SurpriseBaby: {_hasSurprisePregnancy}",
                $"GenderNeutralityMod: {_hasGenderNeutralityMod}, PregnancyChoice: {_hasPregnancyChoice}",
                $"HaveMoreKids: {_hasHaveMoreKids}",
                $"ChildrenTweaksAPI: {(Integrations.ChildrenTweaksApi != null ? "loaded" : "not available")}",
                ""
            };

            AddConfigSettingsLines(lines, who);
            AddStateLines(lines, who, state);
            AddFriendshipLines(lines, who, resolvedNpcSpouse);
            AddComputedValuesLines(lines, who, state, isPlayerPlayer, resolvedNpcSpouse);
            AddSpecialConditionsLines(lines, who, isPlayerPlayer, resolvedNpcSpouse);
            AddTonightOutlookLines(lines, who, state, isPlayerPlayer, resolvedNpcSpouse);

            lines.Add("");
            lines.Add("");
            return lines;
        }

        private string GetCoupleTypeDescription(bool isPlayerPlayer, Farmer? playerSpouse, bool hasNpcSpouse, string? npcSpouseName)
        {
            if (isPlayerPlayer) return $"Player x Player (Spouse: {playerSpouse?.Name ?? "unknown"})";
            if (hasNpcSpouse) return $"Player x NPC (Spouse: {npcSpouseName})";
            return "No spouse";
        }

        private void AddConfigSettingsLines(List<string> lines, Farmer? who)
        {
            var config = GetConfig(who);
            lines.Add("CONFIG SETTINGS:");
            lines.Add($"Mode: {config.Mode}, Trying Mode: {config.TryingForBabyMode}");
            lines.Add($"Enable for Player NPC: {config.EnablePregnancyOddsForPlayerNPC}, Enable for Player Player: {config.EnablePregnancyOddsForPlayerPlayer}");

            lines.Add($"Farmer can receive Questions: {GetEffectiveFarmerCanReceiveQuestions(who)}, Enable Questions for Roommates: {GetEffectiveEnableQuestionsForRoommates(who)}");
            lines.Add($"Allow Roommate Pregnancies: {GetEffectiveAllowRoommatePregnancies(who)}");
            lines.Add($"Adoption-Spouse Question Mode: {GetEffectiveAdoptionSpouseQuestionMode(who)}");
            lines.Add($"Impossible Pairing Target: {GetEffectiveImpossiblePairingTarget(who)}");

            string NormalRngNote = config.Mode != PregnancyMode.NormalRng ? " (not used in this mode)" : "";
            lines.Add($"Normal Rng Percent: {config.NormalRngPercent}%{NormalRngNote}, Min Hearts for Pregnancy: {GetEffectiveMinHeartsFromMods(who)}");
            lines.Add($"Ask Chance: {config.AskChanceAtMinHeartsPercent}%-{config.AskChanceAtMaxHeartsPercent}%");

            if (config.Mode == PregnancyMode.Incremental)
                lines.Add($"Incremental: Start={config.IncrementalStartPercent}%, Step={config.IncrementalStepPercent}%, Max={config.IncrementalMaxPercent}%");
            else if (config.Mode == PregnancyMode.Cycle)
                lines.Add($"Cycle: Window={config.CycleFertileWindow}, Fertile Chance={config.CycleFertileChance}, OffCycle Base={config.CycleBaseChance}");

            lines.Add("");
        }

        private void AddStateLines(List<string> lines, Farmer? who, FarmerPregnancyState? state)
        {
            lines.Add("CURRENT STATE:");
            if (state == null || who == null)
            {
                lines.Add("(No state available)");
                return;
            }

            lines.Add($"Is passively trying for baby: {state.IsTryingForBaby}");
            lines.Add($"Pregnancies with Farmer possible: {ArePregnanciesWithFarmerPossible(who)}");

            var hostSettings = GetHostSettings();
            string incrementalNote = hostSettings.Mode != PregnancyMode.Incremental ? " (not used in current mode)" : "";
            lines.Add($"Incremental Current Percent: {state.IncrementalCurrentPercent?.ToString() ?? "N/A"}%{incrementalNote}");

            lines.Add($"Last asked total Days: {state.LastAskedTotalDays?.ToString() ?? "never"}");
            lines.Add($"Can become pregnant: {CanFarmerBecomePregnant(who)}, Can get others pregnant: {CanFarmerGetOthersPregnant(who)}");

            if (hostSettings.Mode == PregnancyMode.Cycle && state.CycleOvulationDay.HasValue)
            {
                lines.Add($"Cycle: Season={state.CycleSeason}, Ovulation=Day {state.CycleOvulationDay}, " +
                          $"Window=({state.CycleFertileDaysBefore} before / {state.CycleFertileDaysAfter} after), " +
                          $"Fertile Window Chance={state.CycleFertileChancePercent}%");
            }

            lines.Add("");
        }

        private void AddFriendshipLines(List<string> lines, Farmer? who, NPC? resolvedNpcSpouse)
        {
            lines.Add("FRIENDSHIP (Resolved Spouse):");
            Friendship? friendship = null;
            string spouseName = "unknown";

            if (resolvedNpcSpouse != null && who != null && who.friendshipData.TryGetValue(resolvedNpcSpouse.Name, out var resolvedFriendship))
            {
                friendship = resolvedFriendship;
                spouseName = resolvedNpcSpouse.Name;
            }
            else if (who != null)
            {
                friendship = who.GetSpouseFriendship();
                spouseName = who.spouse ?? "unknown";
            }

            if (friendship != null && who != null)
            {
                lines.Add($"Spouse: {spouseName}, Hearts: {friendship.Points / 250} ({friendship.Points} points), " +
                          $"Pregnant: {(friendship.NextBirthingDate != null ? friendship.NextBirthingDate.ToString() : "no")}, " +
                          $"Children: {who.getChildrenCount()}");
            }
            else
            {
                lines.Add("(No friendship data)");
            }
            lines.Add("");
        }

        private void AddComputedValuesLines(List<string> lines, Farmer? who, FarmerPregnancyState? state, bool isPlayerPlayer,
            NPC? resolvedNpcSpouse)
        {
            lines.Add("COMPUTED VALUES:");
            lines.Add($"Can Question be asked: {CanPregnancyAttemptOccur(who, isPlayerPlayer)}");
            if (!isPlayerPlayer && who != null)
            {
                var spouse = TryGetSpouse(who);
                bool canActuallyGetPregnant = spouse != null && CanPregnancyOccurBetweenFarmerAndNpc(who, spouse);
                lines.Add($"Can actual Pregnancy occur: {canActuallyGetPregnant}");
            }

            lines.Add($"Has required Hearts: {HasRequiredHearts(who)}, Has existing Pregnancy: {HasAnyExistingPregnancy(who)}");

            if (state != null && who != null)
            {
                lines.Add($"Ask Chance: {ComputeAskChanceToday(who, state, isPlayerPlayer):P2}");

                if (GetHostSettings().Mode == PregnancyMode.Cycle)
                {
                    bool inWindow = false;
                    bool forceCycleAsk = false;
                    int cycleChance = ComputeCycleChance(who, isPlayerPlayer);
                    string chanceSource = "off-cycle base";

                    if (!isPlayerPlayer && who != null && resolvedNpcSpouse != null)
                    {
                        bool useNpcCycle = false;
                        bool isImpossiblePairing = IsImpossiblePairingWithAllowedPregnancy(who, resolvedNpcSpouse);

                        if (isImpossiblePairing && GetEffectiveImpossiblePairingTarget(who) == ImpossiblePairingPregnantTarget.Partner)
                        {
                            useNpcCycle = true;
                        }
                        else if (!isImpossiblePairing)
                        {
                            bool farmerCanImpregnate = CanFarmerGetOthersPregnant(who);
                            bool spouseFemale = resolvedNpcSpouse.Gender != Gender.Male;
                            bool isAdopt = resolvedNpcSpouse.isAdoptionSpouse();
                            if (farmerCanImpregnate && spouseFemale && !isAdopt)
                                useNpcCycle = true;
                        }

                        if (useNpcCycle)
                        {
                            var npcState = GetOrCreateNpcState(resolvedNpcSpouse);
                            EnsureNpcCycleInitializedForSeason(resolvedNpcSpouse, npcState);
                            inWindow = IsTodayInNpcFertileWindow(npcState);
                            forceCycleAsk = inWindow && npcState.LastCycleFertileAskYear != Game1.year;
                            cycleChance = ComputeNpcCycleChance(resolvedNpcSpouse);
                            chanceSource = inWindow ? "fertile window" : "off-cycle base";
                        }
                        else if (CanFarmerBecomePregnantWithPartner(who, resolvedNpcSpouse))
                        {
                            inWindow = IsTodayInFertileWindow(who, state);
                            forceCycleAsk = inWindow && ShouldForceCycleAskThisYear(who, state);
                            chanceSource = inWindow ? "fertile window" : "off-cycle base";
                        }
                    }
                    else if (CanFarmerBecomePregnant(who))
                    {
                        inWindow = IsTodayInFertileWindow(who, state);
                        forceCycleAsk = inWindow && ShouldForceCycleAskThisYear(who, state);
                        chanceSource = inWindow ? "fertile window" : "off-cycle base";
                    }

                    lines.Add($"In fertile Window: {inWindow}, force Question because of Cycle: {forceCycleAsk}");
                    lines.Add($"Effective Chance today: {cycleChance}% ({chanceSource})");
                }
            }
            lines.Add("");
        }

        private void AddSpecialConditionsLines(List<string> lines, Farmer? who, bool isPlayerPlayer, NPC? resolvedNpcSpouse = null)
        {
            lines.Add("SPECIAL CONDITIONS:");
            bool spouseBirthday = isPlayerPlayer ? false : IsSpouseBirthday(resolvedNpcSpouse);
            bool anniversary = isPlayerPlayer ? false : (who != null && resolvedNpcSpouse != null && IsWeddingAnniversary(who, resolvedNpcSpouse));

            lines.Add($"Spouse Birthday: {spouseBirthday}, Anniversary: {anniversary}, " +
                      $"Special Day: {IsSpecialDayForBoost(who, isPlayerPlayer)}");
        }

        private void AddTonightOutlookLines(List<string> lines, Farmer? who, FarmerPregnancyState? state, bool isPlayerPlayer, NPC? resolvedNpcSpouse)
        {
            lines.Add("");
            lines.Add("TONIGHT'S OUTLOOK:");
            if (who == null || state == null)
            {
                lines.Add("(Cannot compute - no farmer/state)");
                return;
            }

            var config = GetConfig(who);
            var spouse = isPlayerPlayer ? null : (resolvedNpcSpouse ?? TryGetSpouse(who));
            bool pregnanciesPossible = ArePregnanciesWithFarmerPossible(who);
            Farmer? playerSpouse = null;
            if (isPlayerPlayer)
                IsPlayerPlayerCouple(who, out playerSpouse);

            var blockers = new List<string>();

            if (!config.EnableMod)
                blockers.Add("Mod disabled");
            if (!isPlayerPlayer && !config.EnablePregnancyOddsForPlayerNPC)
                blockers.Add("PlayerxNPC odds disabled");
            if (isPlayerPlayer && !config.EnablePregnancyOddsForPlayerPlayer)
                blockers.Add("PlayerxPlayer odds disabled");
            if (!HasRequiredHearts(who))
                blockers.Add($"Hearts below minimum ({GetEffectiveMinHeartsFromMods(who)})");
            if (HasAnyExistingPregnancy(who))
                blockers.Add("Already pregnant");
            if (!isPlayerPlayer && !pregnanciesPossible)
                blockers.Add("Pregnancies with Farmer possible=false (no pregnancy)");
            if (!isPlayerPlayer && !GetEffectiveFarmerCanReceiveQuestions(who))
                blockers.Add("Farmer can receive questions=false (no questions)");
            if (!isPlayerPlayer && spouse != null && who.isRoommate(spouse.Name))
                blockers.Add("Roommate (question only, no pregnancy)");
            if (!isPlayerPlayer && spouse != null && spouse.isAdoptionSpouse() &&
                GetEffectiveAdoptionSpouseQuestionMode(who) == AdoptionSpouseQuestionMode.OverwriteAdoptionDialogue &&
                !ShouldAllowPregnancyForAdoptionSpouse(who))
                blockers.Add("Adoption spouse overwrite mode (question only)");
            bool hasEligiblePairing = false;
            if (isPlayerPlayer && playerSpouse != null)
            {
                hasEligiblePairing = CanPregnancyOccurBetweenFarmers(who, playerSpouse);
                if (!hasEligiblePairing)
                    blockers.Add("No eligible pairing (same-sex / pregnancy settings)");
            }
            else if (!isPlayerPlayer)
            {
                if (spouse != null)
                {
                    hasEligiblePairing = CanPregnancyOccurBetweenFarmerAndNpc(who, spouse);
                    if (!hasEligiblePairing)
                        blockers.Add("No eligible pairing (same-sex / pregnancy settings)");
                }
                else
                {
                    var allSpouses = GetAllSpouses(who);
                    hasEligiblePairing = allSpouses.Values.Any(s => s != null && CanPregnancyOccurBetweenFarmerAndNpc(who, s));
                    if (!hasEligiblePairing && allSpouses.Count > 0)
                        blockers.Add("No eligible pairing (same-sex / pregnancy settings)");
                    else if (allSpouses.Count == 0)
                        blockers.Add("No spouse");
                }
            }

            bool canAttempt = CanPregnancyAttemptOccur(who, isPlayerPlayer);
            double askChance = state != null ? ComputeAskChanceToday(who, state, isPlayerPlayer) : 0;

            lines.Add($"Can question occur: {canAttempt}, Ask Chance Today: {askChance:P1}");

            bool questionOnly = !isPlayerPlayer && state != null && (
                !pregnanciesPossible ||
                (spouse != null && who.isRoommate(spouse.Name)));

            if (!config.FarmerCanReceiveQuestions && !isPlayerPlayer)
                lines.Add($"Question for Pregnancy Possible: N/A (questions disabled, hidden pregnancy rolls only)");
            else if (questionOnly)
                lines.Add($"Pregnancy Possible: No (question-only mode active)");
            else if (blockers.Count == 0)
                lines.Add($"Question for Pregnancy Possible: Yes");
            else
                lines.Add($"Pregnancy Possible: No");

            if (blockers.Count > 0)
                lines.Add($"Blockers: {string.Join(", ", blockers)}");
            else
                lines.Add("Blockers: None");
        }

        internal void LogDebugQuestionInfo(Farmer? who, string answer, bool isPlayerPlayer, string context)
        {
            var config = GetConfig(who);
            if (!config.DebugMode || who == null) return;

            var state = GetOrCreateState(who);
            int chance = config.Mode switch
            {
                PregnancyMode.Incremental => state?.IncrementalCurrentPercent ?? config.IncrementalStartPercent,
                PregnancyMode.Cycle => ComputeCycleChance(who, isPlayerPlayer),
                _ => config.NormalRngPercent
            };

            Log.Info("");
            Log.Info("");
            Log.Info($"PREGNANCY QUESTION {context}:");
            Log.Info("");
            Log.Info($"Farmer: {who.Name}, Type: {(isPlayerPlayer ? "Player x Player" : "Player x NPC")}");
            Log.Info($"Answer: \"{answer}\", Is a Reconfirmation: {_isConfirmationQuestion}");
            Log.Info($"Is passively trying: {state?.IsTryingForBaby}, Chance: {chance}%, Mode: {config.Mode}");
            if (config.BoostChanceOnSpecialDays && IsSpecialDayForBoost(who, isPlayerPlayer))
                Log.Info("Special Day Boost: Yes (ask chance doubled)");
            Log.Info("");
        }

        internal void LogDebugRoll(Farmer? who, bool isPlayerPlayer, int pregSuccessPercent, double roll, bool success)
        {
            var config = GetConfig(who);
            if (!config.DebugMode || who == null) return;

            string spouseName = "unknown";
            Farmer? playerSpouseRef = null;
            NPC? npcSpouse = null;
            if (isPlayerPlayer && IsPlayerPlayerCouple(who, out var playerSpouse) && playerSpouse != null)
            {
                spouseName = playerSpouse.Name;
                playerSpouseRef = playerSpouse;
            }
            else if (!isPlayerPlayer)
            {
                var state = GetOrCreateState(who);
                npcSpouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                spouseName = npcSpouse?.Name ?? "unknown";
            }

            bool spouseWasPregnant = false;
            string spousePregnancyBefore = "N/A";

            if (isPlayerPlayer && playerSpouseRef != null)
            {
                var spouseFriendship = who.GetSpouseFriendship();
                spouseWasPregnant = spouseFriendship?.NextBirthingDate != null;
                spousePregnancyBefore = spouseWasPregnant ? $"Yes (Due: {spouseFriendship!.NextBirthingDate})" : "No";
            }
            else if (!isPlayerPlayer && npcSpouse != null)
            {
                if (who.friendshipData.TryGetValue(npcSpouse.Name, out var friendship) && friendship != null)
                {
                    spouseWasPregnant = friendship.NextBirthingDate != null;
                    spousePregnancyBefore = spouseWasPregnant ? $"Yes (Due: {friendship.NextBirthingDate})" : "No";
                }
            }

            int currentHearts = GetCurrentSpouseHearts(who);
            int minHearts = GetEffectiveMinHeartsFromMods(who);
            var farmhouse = Utility.getHomeOfFarmer(who);
            int houseLevel = farmhouse?.upgradeLevel ?? 0;
            int cribStyle = farmhouse?.cribStyle.Value ?? 0;
            int childCount = who.getChildrenCount();

            var blockers = new List<string>();
            if (houseLevel < 2) blockers.Add($"House upgrade level {houseLevel} < 2");
            if (cribStyle <= 0) blockers.Add("No crib (cribStyle=0)");
            int effectiveMaxChildren = GetEffectiveMaxChildrenFromMods();
            if (childCount >= effectiveMaxChildren && !_hasHaveMoreKids)
                blockers.Add($"Already have {childCount} children (max {effectiveMaxChildren} - HaveMoreKids: {_hasHaveMoreKids}, FreeLove/PolySweet MaxChildren: {effectiveMaxChildren})");
            if (currentHearts < minHearts) blockers.Add($"Hearts {currentHearts} < min required {minHearts}");
            if (spouseWasPregnant) blockers.Add("Already pregnant");

            string fertileWindowInfo = "";
            if (config.Mode == PregnancyMode.Cycle)
            {
                bool inFertileWindow = false;
                if (!isPlayerPlayer && npcSpouse != null)
                {
                    var npcState = GetOrCreateNpcState(npcSpouse);
                    inFertileWindow = IsTodayInNpcFertileWindow(npcState);
                }
                else
                {
                    var state = GetOrCreateState(who);
                    if (state != null)
                        inFertileWindow = IsTodayInFertileWindow(who, state);
                }
                fertileWindowInfo = inFertileWindow ? "Yes" : $"No (base chance: {GetCycleBaseChancePercent(config.CycleBaseChance)}%)";
            }

            Log.Info("");
            Log.Info("* PREGNANCY ROLL *");
            Log.Info($"Mode: {config.Mode}");
            Log.Info($"Farmer: {who.Name}");
            Log.Info($"Spouse: {spouseName} ({(isPlayerPlayer ? "Player" : "NPC")})");
            Log.Info($"Hearts: {currentHearts} (min required: {minHearts})");
            Log.Info($"House Level: {houseLevel} | Crib: {(cribStyle > 0 ? "Yes" : "No")} | Children: {childCount}");
            if (config.Mode == PregnancyMode.Cycle)
                Log.Info($"In Fertile Window: {fertileWindowInfo}");
            Log.Info($"Pregnant Before Roll: {spousePregnancyBefore}");
            Log.Info($"Required: {pregSuccessPercent}% | Rolled: {roll:P2} ({roll * 100:F2}%)");
            Log.Info($"Result: {(success ? "SUCCESS - Pregnancy will occur!" : "FAILED - No pregnancy")}");

            if (success)
            {
                Log.Info($"Pregnant After Roll: Yes");
            }

            if (!success && blockers.Count > 0)
            {
                Log.Info($"Potential Blockers: {string.Join(", ", blockers)}");
            }

            if (!success && roll <= pregSuccessPercent / 100.0 && blockers.Count > 0)
            {
                Log.Info($"Note: Roll passed ({roll:P2} <= {pregSuccessPercent}%) but blocked by: {string.Join(", ", blockers)}");
            }

            Log.Info("");
        }

        internal void LogDebugAllPairingsState(string context)
        {
            if (!Config.DebugMode) return;

            Log.Info("");
            Log.Info("");
            Log.Info($"* PREGNANCY STATE OVERVIEW {context}");
            Log.Info($"  Date: {Game1.currentSeason} {Game1.dayOfMonth}, Year {Game1.year}");
            Log.Info("");

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer == null) continue;

                LogDebugFarmerPairingState(farmer);
            }

            Log.Info("");
            Log.Info("");
        }

        private void LogDebugFarmerPairingState(Farmer farmer)
        {
            var state = GetOrCreateState(farmer);
            bool isPlayerPlayer = IsPlayerPlayerCouple(farmer, out var playerSpouse);
            var spouses = GetAllSpouses(farmer);

            Log.Info("");
            Log.Info($"* {farmer.Name} (Farmer/Farmhand) *");
            Log.Info($"Children: {farmer.getChildrenCount()}");
            Log.Info($"Can Become Pregnant: {CanFarmerBecomePregnant(farmer)}");
            Log.Info($"Can Get Others Pregnant: {CanFarmerGetOthersPregnant(farmer)}");

            if (state != null)
            {
                Log.Info($"Passively Trying for Baby: {state.IsTryingForBaby}");

                var hostSettings = GetHostSettings();
                if (hostSettings.Mode == PregnancyMode.Cycle && state.CycleOvulationDay.HasValue)
                {
                    bool inWindow = IsTodayInFertileWindow(farmer, state);
                    Log.Info($"Fertile Window: Day {state.CycleOvulationDay - state.CycleFertileDaysBefore} to {state.CycleOvulationDay + state.CycleFertileDaysAfter} | In Window: {inWindow}");
                }
                else if (hostSettings.Mode == PregnancyMode.Incremental)
                {
                    Log.Info($"Current Incremental Chance: {state.IncrementalCurrentPercent ?? hostSettings.IncrementalStartPercent}%");
                }
            }

            if (isPlayerPlayer && playerSpouse != null)
            {
                var spouseFriendship = farmer.GetSpouseFriendship();
                bool isPregnant = spouseFriendship?.NextBirthingDate != null;
                string pregnancyStatus = isPregnant ? $"Yes (Due: {spouseFriendship!.NextBirthingDate})" : "No";

                Log.Info($"Spouse: {playerSpouse.Name} (Player)");
                Log.Info($"Pregnant: {pregnancyStatus}");
                Log.Info($"Can Become Pregnant: {CanFarmerBecomePregnant(playerSpouse)}");
            }

            foreach (var kvp in spouses)
            {
                var npc = kvp.Value;
                if (npc == null) continue;

                bool npcIsFemale = npc.Gender != Gender.Male;
                var friendship = farmer.friendshipData.ContainsKey(npc.Name) ? farmer.friendshipData[npc.Name] : null;
                bool isPregnant = friendship?.NextBirthingDate != null;
                string pregnancyStatus = isPregnant ? $"Yes (Due: {friendship!.NextBirthingDate})" : "No";

                Log.Info($"Spouse: {npc.Name} (NPC, {(npcIsFemale ? "Female" : "Male")})");
                Log.Info($"Hearts: {(friendship?.Points ?? 0) / 250}");
                Log.Info($"Pregnant: {pregnancyStatus}");

                if (npcIsFemale && GetHostSettings().Mode == PregnancyMode.Cycle)
                {
                    var npcState = GetOrCreateNpcState(npc);
                    if (npcState.CycleOvulationDay.HasValue)
                    {
                        bool inWindow = IsTodayInNpcFertileWindow(npcState);
                        Log.Info($"    Fertile Window: Day {npcState.CycleOvulationDay - npcState.CycleFertileDaysBefore} to {npcState.CycleOvulationDay + npcState.CycleFertileDaysAfter} | In Window: {inWindow}");
                    }
                }
            }
        }

        #region Formatting Helpers

        internal bool TryFormatQuestionText(
            string? raw,
            object[] args,
            string contextLabel,
            out string formatted,
            out string? error)
        {
            formatted = raw ?? "";
            error = null;

            if (string.IsNullOrWhiteSpace(raw))
            {
                formatted = "";
                return true;
            }

            int braceBalance = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '{')
                {
                    if (i + 1 < raw.Length && raw[i + 1] == '{')
                    {
                        i++;
                        continue;
                    }
                    braceBalance++;
                    int j = i + 1;
                    int idx = 0;
                    bool hasDigits = false;
                    while (j < raw.Length && char.IsDigit(raw[j]))
                    {
                        hasDigits = true;
                        idx = idx * 10 + (raw[j] - '0');
                        j++;
                    }

                    if (hasDigits && idx >= args.Length)
                    {
                        error = $"Placeholder index {{{idx}}} out of range (args={args.Length})";
                        this.LogDebuggingWarning($"[{contextLabel}] Format error: {error}. Text='{raw}'");
                        return false;
                    }
                }
                else if (c == '}')
                {
                    if (i + 1 < raw.Length && raw[i + 1] == '}')
                    {
                        i++;
                        continue;
                    }
                    braceBalance--;
                    if (braceBalance < 0)
                    {
                        error = "Unmatched '}'";
                        this.LogDebuggingWarning($"[{contextLabel}] Format error: {error}. Text='{raw}'");
                        return false;
                    }
                }
            }

            if (braceBalance != 0)
            {
                error = "Unmatched '{'";
                this.LogDebuggingWarning($"[{contextLabel}] Format error: {error}. Text='{raw}'");
                return false;
            }

            try
            {
                formatted = string.Format(raw, args);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                this.LogDebuggingWarning($"[{contextLabel}] Format exception: {error}. Text='{raw}'");
                return false;
            }
        }

        #endregion
    }
}
