using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Delegates;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded
{
internal sealed class GameStateQueryManager : ModManagerBase
{
        internal GameStateQueryManager(ModEntry mod)
            : base(mod)
        {
        }

    internal void RecordQuestionHistory(Farmer who, string? partnerName, bool isPlayerPlayer,
        bool hadPregnancyChance, int? pregnancyChancePercent, bool wasSuccessful, bool answeredYes)
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer)
            return;

        var entry = new QuestionHistoryEntry
        {
            DayAsked = Game1.Date.TotalDays,
            FarmerId = who.UniqueMultiplayerID,
            PartnerName = partnerName,
            IsPlayerPlayer = isPlayerPlayer,
            HadPregnancyChance = hadPregnancyChance,
            PregnancyChancePercent = pregnancyChancePercent,
            WasSuccessful = wasSuccessful,
            AnsweredYes = answeredYes
        };

        var globalState = Mod.Multiplayer.GetGlobalState();
        globalState.QuestionHistory.Add(entry);

        var cutoffDay = Game1.Date.TotalDays - 28;
        globalState.QuestionHistory.RemoveAll(e => e.DayAsked < cutoffDay);
        Mod.Multiplayer.WriteGlobalStateToModData(globalState);
    }

    internal void ScheduleQuestionForTonight(Farmer who, string? partnerName, bool isPlayerPlayer)
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer)
            return;

        var globalState = Mod.Multiplayer.GetGlobalState();
        globalState.ScheduledQuestionsTonight.RemoveAll(q => q.FarmerId == who.UniqueMultiplayerID);

        globalState.ScheduledQuestionsTonight.Add(new ScheduledQuestion
        {
            FarmerId = who.UniqueMultiplayerID,
            PartnerName = partnerName,
            IsPlayerPlayer = isPlayerPlayer
        });

        Mod.Multiplayer.WriteGlobalStateToModData(globalState);
    }

    internal void ClearScheduledQuestions()
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer)
            return;

        var globalState = Mod.Multiplayer.GetGlobalState();
        globalState.ClearScheduledQuestions();
        Mod.Multiplayer.WriteGlobalStateToModData(globalState);
    }

    #region GameStateQueries

    internal void RegisterGameStateQueries()
    {
            // camiska.PregnancyOddsExpanded_IS_PREGNANT <targetType> [targetName] [partnerName] [minDaysPregnant] [maxDaysPregnant]
            // <targetType>: Farmer or NPC
            // [targetName]: Current, Host, Any, or a specific name (default: Current for Farmer)
            // [partnerName]: optional partner filter (NPC or player name)
            // [minDaysPregnant]: optional minimum days pregnant (0-14)
            // [maxDaysPregnant]: optional maximum days pregnant (0-14)
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_IS_PREGNANT", IsPregnantQuery);

            // camiska.PregnancyOddsExpanded_DAYS_PREGNANT <targetType> [targetName] [partnerName] <comparison> <value>
            // <targetType>: Farmer or NPC
            // [targetName]: optional (default: Current for Farmer)
            // [partnerName]: optional partner filter (NPC or player name)
            // <comparison>: ==, !=, <, <=, >, >=
            // <value>: integer days
            // Examples:
            // camiska.PregnancyOddsExpanded_DAYS_PREGNANT Farmer >= 7
            // camiska.PregnancyOddsExpanded_DAYS_PREGNANT Farmer Current >= 7
            // camiska.PregnancyOddsExpanded_DAYS_PREGNANT Farmer Current Penny >= 7
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_DAYS_PREGNANT", DaysPregnantQuery);

            // camiska.PregnancyOddsExpanded_DAYS_UNTIL_BIRTH <targetType> [targetName] [partnerName] <comparison> <value>
            // <targetType>: Farmer or NPC
            // [targetName]: optional (default: Current for Farmer)
            // [partnerName]: optional partner filter (NPC or player name)
            // <comparison>: ==, !=, <, <=, >, >=
            // <value>: integer days
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_DAYS_UNTIL_BIRTH", DaysUntilBirthQuery);

            // camiska.PregnancyOddsExpanded_IS_IN_FERTILE_WINDOW [targetType] [targetName]
            // [targetType]: Farmer or NPC (default: Farmer)
            // [targetName]: Current, Host, or specific name (default: Current)
            // Returns true if the target is currently in their fertile window (Cycle mode only)
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_IS_IN_FERTILE_WINDOW", IsInFertileWindowQuery);

            // camiska.PregnancyOddsExpanded_IS_TRYING_FOR_BABY [targetName]
            // [targetName]: Current, Host, or specific farmer name (default: Current)
            // Returns true if the farmer is currently trying for a baby (passive mode)
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_IS_TRYING_FOR_BABY", IsTryingForBabyQuery);

            // camiska.PregnancyOddsExpanded_PREGNANCY_MODE [mode]
            // [mode]: Cycle, NormalRng, Incremental (if provided, returns true when it matches)
            // No argument: always returns true (use it as a simple "mod is active" check)
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_PREGNANCY_MODE", PregnancyModeQuery);

            // camiska.PregnancyOddsExpanded_RECEIVES_QUESTIONS [targetName]
            // [targetName]: Current, Host, or specific farmer name (default: Current)
            // Returns true if the farmer can receive pregnancy questions
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_RECEIVES_QUESTIONS", ReceivesQuestionsQuery);

            // camiska.PregnancyOddsExpanded_CAN_HAVE_PREGNANCIES [targetName]
            // [targetName]: Current, Host, or specific farmer name (default: Current)
            // Returns true if pregnancies with the farmer are possible
            GameStateQuery.Register("camiska.PregnancyOddsExpanded_CAN_HAVE_PREGNANCIES", CanHavePregnanciesQuery);

            var registeredQueries = new[]
            {
                "camiska.PregnancyOddsExpanded_IS_PREGNANT",
                "camiska.PregnancyOddsExpanded_DAYS_PREGNANT",
                "camiska.PregnancyOddsExpanded_DAYS_UNTIL_BIRTH",
                "camiska.PregnancyOddsExpanded_IS_IN_FERTILE_WINDOW",
                "camiska.PregnancyOddsExpanded_IS_TRYING_FOR_BABY",
                "camiska.PregnancyOddsExpanded_PREGNANCY_MODE",
                "camiska.PregnancyOddsExpanded_RECEIVES_QUESTIONS",
                "camiska.PregnancyOddsExpanded_CAN_HAVE_PREGNANCIES"
            };
            Log.Info($"Registered {registeredQueries.Length} GameStateQueries: {string.Join(", ", registeredQueries)}");
        }

        private static bool IsPregnantQuery(string[] query, GameStateQueryContext context)
        {
            if (query.Length < 2)
                return false;

            var targetType = ArgUtility.Get(query, 1)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(targetType))
                return false;

            var targetName = ArgUtility.Get(query, 2, "current", allowBlank: false);
            var candidatePartner = ArgUtility.Get(query, 3);
            var partnerName = !string.IsNullOrWhiteSpace(candidatePartner) && !int.TryParse(candidatePartner, out _)
                ? candidatePartner
                : null;

            int argOffset = partnerName != null ? 4 : 3;
            int? minDays = int.TryParse(ArgUtility.Get(query, argOffset), out var min) ? min : null;
            int? maxDays = int.TryParse(ArgUtility.Get(query, argOffset + 1), out var max) ? max : null;

            var info = PregnancyTokenHelper.GetPregnancyInfo(targetType, targetName, partnerName);
            if (info == null)
                return false;

            if (minDays.HasValue && info.DaysPregnant < minDays.Value)
                return false;
            if (maxDays.HasValue && info.DaysPregnant > maxDays.Value)
                return false;

            return true;
        }

        private static bool DaysPregnantQuery(string[] query, GameStateQueryContext context)
        {
            if (query.Length < 4)
                return false;

            var targetType = ArgUtility.Get(query, 1)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(targetType))
                return false;

            var targetName = ArgUtility.Get(query, 2, "current", allowBlank: false);
            string? partnerName = null;
            string comparison;
            int value;
            if (IsComparisonOperator(ArgUtility.Get(query, 3)))
            {
                comparison = ArgUtility.Get(query, 3)!;
                if (!int.TryParse(ArgUtility.Get(query, 4), out value))
                    return false;
            }
            else if (query.Length >= 6 && IsComparisonOperator(ArgUtility.Get(query, 4)))
            {
                partnerName = ArgUtility.Get(query, 3);
                comparison = ArgUtility.Get(query, 4)!;
                if (!int.TryParse(ArgUtility.Get(query, 5), out value))
                    return false;
            }
            else
            {
                return false;
            }

            var info = PregnancyTokenHelper.GetPregnancyInfo(targetType, targetName, partnerName);
            if (info == null)
                return false;

            return CompareValues(info.DaysPregnant, comparison, value);
        }

        private static bool DaysUntilBirthQuery(string[] query, GameStateQueryContext context)
        {
            if (query.Length < 4)
                return false;

            var targetType = ArgUtility.Get(query, 1)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(targetType))
                return false;

            var targetName = ArgUtility.Get(query, 2, "current", allowBlank: false);

            string? partnerName = null;
            string comparison;
            int value;

            if (IsComparisonOperator(ArgUtility.Get(query, 3)))
            {
                comparison = ArgUtility.Get(query, 3)!;
                if (!int.TryParse(ArgUtility.Get(query, 4), out value))
                    return false;
            }
            else if (query.Length >= 6 && IsComparisonOperator(ArgUtility.Get(query, 4)))
            {
                partnerName = ArgUtility.Get(query, 3);
                comparison = ArgUtility.Get(query, 4)!;
                if (!int.TryParse(ArgUtility.Get(query, 5), out value))
                    return false;
            }
            else
            {
                return false;
            }

            var info = PregnancyTokenHelper.GetPregnancyInfo(targetType, targetName, partnerName);
            if (info == null)
                return false;

            return CompareValues(info.DaysUntilBirth, comparison, value);
        }

        private static bool IsComparisonOperator(string s)
            => s is "==" or "!=" or "<" or "<=" or ">" or ">=";

        private static bool CompareValues(int actual, string comparison, int expected)
        {
            return comparison switch
            {
                "==" => actual == expected,
                "!=" => actual != expected,
                "<" => actual < expected,
                "<=" => actual <= expected,
                ">" => actual > expected,
                ">=" => actual >= expected,
                _ => false
            };
        }

        private bool IsInFertileWindowQuery(string[] query, GameStateQueryContext context)
        {
            var targetType = ArgUtility.Get(query, 1, "farmer", allowBlank: false).ToLowerInvariant();
            var targetName = ArgUtility.Get(query, 2, "current", allowBlank: false);

            if (targetType == "farmer")
            {
                var contextualPlayer = context.Player ?? Game1.player;
                if (contextualPlayer == null)
                    return false;

                return WithPlayer(contextualPlayer, targetName, farmer =>
                {
                    var state = Mod.Pregnancy.GetOrCreateState(farmer);
                    return state != null && Mod.Pregnancy.IsTodayInFertileWindow(farmer, state);
                });
            }
            else if (targetType == "npc")
            {
                var npc = Game1.getCharacterFromName(targetName);
                if (npc == null)
                    return false;

                var state = Mod.Pregnancy.GetOrCreateNpcState(npc);
                return Mod.Pregnancy.IsTodayInNpcFertileWindow(state);
            }

            return false;
        }

        private bool IsTryingForBabyQuery(string[] query, GameStateQueryContext context)
        {
            var targetName = ArgUtility.Get(query, 1, "current", allowBlank: false);
            var contextualPlayer = context.Player ?? Game1.player;
            if (contextualPlayer == null)
                return false;

            return WithPlayer(contextualPlayer, targetName, farmer =>
            {
                var state = Mod.Pregnancy.GetOrCreateState(farmer);
                return state?.IsTryingForBaby ?? false;
            });
        }

        private bool PregnancyModeQuery(string[] query, GameStateQueryContext context)
        {
            if (query.Length < 2)
                return true; // No mode specified, just check if mod is active

            var requestedMode = ArgUtility.Get(query, 1)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(requestedMode))
                return false;
            var currentMode = Mod.Multiplayer.GetHostSettings().Mode.ToString().ToLowerInvariant();

            return requestedMode == currentMode;
        }

        private bool ReceivesQuestionsQuery(string[] query, GameStateQueryContext context)
        {
            var targetName = ArgUtility.Get(query, 1, "current", allowBlank: false);
            var contextualPlayer = context.Player ?? Game1.player;
            if (contextualPlayer == null)
                return false;

            return WithPlayer(contextualPlayer, targetName, farmer =>
                Mod.Pregnancy.GetEffectiveFarmerCanReceiveQuestions(farmer));
        }

        private bool CanHavePregnanciesQuery(string[] query, GameStateQueryContext context)
        {
            var targetName = ArgUtility.Get(query, 1, "current", allowBlank: false);
            var contextualPlayer = context.Player ?? Game1.player;
            if (contextualPlayer == null)
                return false;

            return WithPlayer(contextualPlayer, targetName, farmer =>
                Mod.Pregnancy.ArePregnanciesWithFarmerPossible(farmer));
        }

        public static bool WithPlayer(Farmer contextualPlayer, string playerKey, Func<Farmer, bool> check)
        {
            if (contextualPlayer == null || check == null)
                return false;

            var farmer = ResolveFarmerFromKey(contextualPlayer, playerKey);
            return farmer != null && check(farmer);
        }

        private static Farmer? ResolveFarmerFromKey(Farmer contextualPlayer, string playerKey)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
                return contextualPlayer;

            var lower = playerKey.ToLowerInvariant();
            return lower switch
            {
                "current" => contextualPlayer,
                "self" => contextualPlayer,
                "context" => contextualPlayer,
                "host" => Game1.MasterPlayer,
                _ => Game1.getAllFarmers().FirstOrDefault(f =>
                    string.Equals(f.Name, playerKey, StringComparison.OrdinalIgnoreCase))
            };
        }

        #endregion
    }

    public class PregnancyInfo
    {
        public string PartnerName { get; set; } = "";

        public int DaysPregnant { get; set; }

        public int DaysUntilBirth { get; set; }

        public bool IsPlayerPlayer { get; set; }
    }

    internal static class PregnancyTokenHelper
    {
        private const int PregnancyDuration = 14;

        public static PregnancyInfo? GetPregnancyInfo(string targetType, string targetName, string? partnerName)
        {
            if (targetType == "farmer")
            {
                var farmer = ResolveFarmer(targetName);
                if (farmer == null)
                    return null;

                return GetFarmerPregnancyInfo(farmer, partnerName);
            }
            else if (targetType == "npc")
            {
                var npc = Game1.getCharacterFromName(targetName);
                if (npc == null)
                    return null;

                return GetNpcPregnancyInfo(npc, partnerName);
            }

            return null;
        }

        private static Farmer? ResolveFarmer(string targetName)
        {
            var lower = targetName.ToLowerInvariant();
            return lower switch
            {
                "current" => Game1.player,
                "host" => Game1.MasterPlayer,
                "any" => Game1.getAllFarmers().FirstOrDefault(f => GetFarmerPregnancyInfo(f, null) != null),
                _ => Game1.getAllFarmers().FirstOrDefault(f =>
                    string.Equals(f.Name, targetName, StringComparison.OrdinalIgnoreCase))
            };
        }

        public static PregnancyInfo? GetFarmerPregnancyInfo(Farmer farmer, string? partnerName = null)
        {
            if (farmer == null)
                return null;

            if (Game1.IsMultiplayer && farmer.team != null)
            {
                foreach (var pair in farmer.team.friendshipData.Pairs)
                {
                    if (pair.Value?.IsMarried() == true &&
                        pair.Key.Contains(farmer.UniqueMultiplayerID) &&
                        pair.Value.NextBirthingDate != null)
                    {
                        var otherPlayerId = pair.Key.GetOther(farmer.UniqueMultiplayerID);
                        var otherPlayer = Game1.GetPlayer(otherPlayerId);
                        var otherName = otherPlayer?.Name ?? "";

                        if (!string.IsNullOrEmpty(partnerName) &&
                            !string.Equals(otherName, partnerName, StringComparison.OrdinalIgnoreCase))
                            continue;

                        var daysUntil = pair.Value.NextBirthingDate.TotalDays - Game1.Date.TotalDays;
                        var daysPregnant = PregnancyDuration - daysUntil;

                        return new PregnancyInfo
                        {
                            PartnerName = otherName,
                            DaysPregnant = Math.Max(0, daysPregnant),
                            DaysUntilBirth = Math.Max(0, daysUntil),
                            IsPlayerPlayer = true
                        };
                    }
                }
            }

            foreach (var kvp in farmer.friendshipData.Pairs)
            {
                if (kvp.Value?.IsMarried() == true && kvp.Value.NextBirthingDate != null)
                {
                    var spouseName = kvp.Key;

                    if (!string.IsNullOrEmpty(partnerName) &&
                        !string.Equals(spouseName, partnerName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var daysUntil = kvp.Value.NextBirthingDate.TotalDays - Game1.Date.TotalDays;
                    var daysPregnant = PregnancyDuration - daysUntil;

                    return new PregnancyInfo
                    {
                        PartnerName = spouseName,
                        DaysPregnant = Math.Max(0, daysPregnant),
                        DaysUntilBirth = Math.Max(0, daysUntil),
                        IsPlayerPlayer = false
                    };
                }
            }

            return null;
        }

        public static PregnancyInfo? GetNpcPregnancyInfo(NPC npc, string? partnerName = null)
        {
            if (npc == null)
                return null;

            var npcName = npc.Name;

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (!string.IsNullOrEmpty(partnerName) &&
                    !string.Equals(farmer.Name, partnerName, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (farmer.friendshipData.TryGetValue(npcName, out var friendship) &&
                    friendship?.IsMarried() == true &&
                    friendship.NextBirthingDate != null)
                {
                    var daysUntil = friendship.NextBirthingDate.TotalDays - Game1.Date.TotalDays;
                    var daysPregnant = PregnancyDuration - daysUntil;

                    return new PregnancyInfo
                    {
                        PartnerName = farmer.Name,
                        DaysPregnant = Math.Max(0, daysPregnant),
                        DaysUntilBirth = Math.Max(0, daysUntil),
                        IsPlayerPlayer = false
                    };
                }
            }

            return null;
        }
    }
}
