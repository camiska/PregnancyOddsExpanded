using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData;
using PregnancyOddsExpanded.Infrastructure;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded
{
internal sealed partial class PregnancyManager
{
    internal bool ShouldAskConfirmStillTrying(Farmer who, FarmerPregnancyState state)
    {
        var config = GetConfig(who);
        if (config.TryingForBabyMode != TryingMode.AskOnceThenPassive || !state.IsTryingForBaby ||
            config.ConfirmStillTryingEverySeasons <= 0)
            return false;

        int currentSeasonIndex = GetSeasonIndex(Game1.currentSeason);
        int lastAskSeason = state.LastConfirmAskSeason ?? GetSeasonIndex(state.TryingStartedSeason);
        int lastAskYear = state.LastConfirmAskYear ?? state.TryingStartedYear ?? Game1.year;
        int totalSeasonsSinceLastAsk = (Game1.year - lastAskYear) * 4 + (currentSeasonIndex - lastAskSeason);

        return totalSeasonsSinceLastAsk >= config.ConfirmStillTryingEverySeasons;
    }

    internal void StartTrying(Farmer who, FarmerPregnancyState state)
    {
        state.IsTryingForBaby = true;
        state.TryingStartedSeason = Game1.currentSeason;
        state.TryingStartedYear = Game1.year;
        state.LastConfirmAskSeason = GetSeasonIndex(Game1.currentSeason);
        state.LastConfirmAskYear = Game1.year;
        WriteFarmerStateToModData(who, state);
    }

    internal void StopTrying(Farmer who, FarmerPregnancyState state, string reason)
    {
        state.IsTryingForBaby = false;
        state.TryingStartedSeason = null;
        state.TryingStartedYear = null;
        state.LastConfirmAskSeason = null;
        state.LastConfirmAskYear = null;
        WriteFarmerStateToModData(who, state);
    }

    internal void RecordConfirmAsk(Farmer who, FarmerPregnancyState state)
    {
        state.LastConfirmAskSeason = GetSeasonIndex(Game1.currentSeason);
        state.LastConfirmAskYear = Game1.year;
        WriteFarmerStateToModData(who, state);
    }

        internal void DoPassivePregnancyRoll(Farmer who, bool isPlayerPlayer)
        {
            if (IsHaveMoreKidsIntegrationActive())
                return;

            var state = GetOrCreateState(who);
            if (state == null || !state.IsTryingForBaby) return;

            if (isPlayerPlayer)
            {
                if (!CanPlayerPlayerPregnancyOccur(who))
                    return;
            }
            else
            {
                if (!CanPlayerNpcPregnancyOccur(who))
                    return;

                if (!ArePregnanciesWithFarmerPossible(who))
                    return;
            }

            var config = GetConfig(who);
            if (!config.EnableMod) return;

            int chancePercent = GetPregnancySuccessPercent(who, isPlayerPlayer);
            chancePercent = Math.Clamp(chancePercent, 0, 100);

            double roll = Game1.random.NextDouble();
            bool success = roll <= chancePercent / 100.0;

            LogDebugRoll(who, isPlayerPlayer, chancePercent, roll, success);

            if (success)
                TrySetPregnancy(who, isPlayerPlayer);

            AfterRoll(who, isPlayerPlayer, success);
        }

        internal void TrySetPregnancy(Farmer who, bool isPlayerPlayer)
        {
            if (IsHaveMoreKidsIntegrationActive())
                return;

            WorldDate birthDate = new(Game1.Date) { TotalDays = Game1.Date.TotalDays + 14 };

            if (isPlayerPlayer)
            {
                var spouseId = who.team?.GetSpouse(who.UniqueMultiplayerID);
                if (spouseId.HasValue && who.team != null)
                {
                    var playerSpouse = Game1.GetPlayer(spouseId.Value);
                    playerSpouse ??= Game1.MasterPlayer?.UniqueMultiplayerID == spouseId.Value ? Game1.MasterPlayer : null;
                    if (playerSpouse == null)
                        return;

                    bool foundPair = false;
                    foreach (var pair in who.team.friendshipData.Pairs)
                    {
                        if (pair.Key.Contains(who.UniqueMultiplayerID) &&
                            pair.Key.Contains(playerSpouse.UniqueMultiplayerID))
                        {
                            pair.Value.NextBirthingDate = birthDate;
                            foundPair = true;
                            break;
                        }
                    }

                    if (!foundPair)
                    {
                        Log.Warn(
                            $"TrySetPregnancy: No friendship pair found for players {who.Name} ({who.UniqueMultiplayerID}) and {playerSpouse.Name} ({playerSpouse.UniqueMultiplayerID}).");
                    }
                }
            }
            else
            {
                var state = GetOrCreateState(who);
                var resolvedSpouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                var target = GetEffectiveImpossiblePairingTarget(who);
                bool farmerBecomesPregnant = false;

                if (resolvedSpouse != null && IsImpossiblePairingWithAllowedPregnancy(who, resolvedSpouse))
                {
                    farmerBecomesPregnant = target == ImpossiblePairingPregnantTarget.Farmer;
                    this.LogDebuggingInfo($"TrySetPregnancy: Impossible pairing with {resolvedSpouse.Name}, target={target}, farmerBecomesPregnant={farmerBecomesPregnant}");
                }
                else if (resolvedSpouse != null)
                {
                    farmerBecomesPregnant = CanFarmerBecomePregnant(who) && !CanFarmerGetOthersPregnant(who);
                    this.LogDebuggingInfo($"TrySetPregnancy: Normal pairing with {resolvedSpouse.Name}, farmerBecomesPregnant={farmerBecomesPregnant}");
                }

                if (farmerBecomesPregnant)
                {
                    if (resolvedSpouse != null && who.friendshipData.TryGetValue(resolvedSpouse.Name, out var friendship))
                    {
                        friendship.NextBirthingDate = birthDate;
                        this.LogDebuggingInfo($"TrySetPregnancy: Set farmer pregnancy via {resolvedSpouse.Name} friendship");
                    }
                    else
                    {
                        var primaryFriendship = who.GetSpouseFriendship();
                        if (primaryFriendship != null)
                        {
                            primaryFriendship.NextBirthingDate = birthDate;
                            this.LogDebuggingInfo($"TrySetPregnancy: Set farmer pregnancy via primary spouse friendship");
                        }
                    }
                }
                else
                {
                    if (resolvedSpouse != null && who.friendshipData.TryGetValue(resolvedSpouse.Name, out var friendship))
                    {
                        friendship.NextBirthingDate = birthDate;
                        NotifyOtherModsOfPregnantSpouse(resolvedSpouse.Name);
                        this.LogDebuggingInfo($"TrySetPregnancy: Set NPC pregnancy for {resolvedSpouse.Name}");
                    }
                    else
                    {
                        var primaryFriendship = who.GetSpouseFriendship();
                        if (primaryFriendship != null)
                        {
                            primaryFriendship.NextBirthingDate = birthDate;
                            this.LogDebuggingInfo($"TrySetPregnancy: Set NPC pregnancy via primary spouse friendship");
                        }
                    }
                }
            }
        }

        internal void NotifyOtherModsOfPregnantSpouse(string spouseName)
        {
            if (string.IsNullOrEmpty(spouseName))
                return;

            if (Integrations.FreeLoveApi != null)
            {
                try
                {
                    Integrations.FreeLoveApi.SetLastPregnantSpouse(spouseName);
                    this.LogDebuggingInfo($"NotifyOtherModsOfPregnantSpouse: Notified FreeLove of pregnant spouse: {spouseName}");
                }
                catch (Exception ex)
                {
                    this.LogDebuggingWarning($"NotifyOtherModsOfPregnantSpouse: Failed to notify FreeLove: {ex.Message}");
                }
            }

            if (Integrations.PolyamorySweetLoveApi != null)
            {
                try
                {
                    Integrations.PolyamorySweetLoveApi.SetLastPregnantSpouse(spouseName);
                    this.LogDebuggingInfo($"NotifyOtherModsOfPregnantSpouse: Notified PolyamorySweetLove of pregnant spouse: {spouseName}");
                }
                catch (Exception ex)
                {
                    this.LogDebuggingWarning($"NotifyOtherModsOfPregnantSpouse: Failed to notify PolyamorySweetLove: {ex.Message}");
                }
            }
        }


        internal PregnancyChoiceMode GetEffectivePregnancyChoiceMode(Farmer? farmer)
        {
            var overrides = GetFarmerOverrides(farmer);
            if (overrides.PregnancyChoiceSetting != null)
                return overrides.PregnancyChoiceSetting.Value;

            if (_hasPregnancyChoice)
                return GetPregnancyChoiceConfigValue();

            return GetEffectivePregnancyChoiceSetting(farmer);
        }


        internal bool ShouldSkipDueToPregnancyChoice(Farmer? farmer)
        {
            if (!_hasPregnancyChoice) return false;
            return GetEffectivePregnancyChoiceMode(farmer) == PregnancyChoiceMode.AlwaysAdopt;
        }


        internal bool ShouldAllowPregnancyForAdoptionSpouse(Farmer? farmer)
        {
            if (!_hasPregnancyChoice) return false;
            var mode = GetEffectivePregnancyChoiceMode(farmer);
            return mode == PregnancyChoiceMode.SpousePregnant || mode == PregnancyChoiceMode.PlayerPregnant;
        }

    }
}
