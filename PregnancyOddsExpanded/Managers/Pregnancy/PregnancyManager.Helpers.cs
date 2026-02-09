using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Delegates;
using StardewValley.Events;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Network;
using PregnancyOddsExpanded.Infrastructure;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded
{
internal sealed partial class PregnancyManager
{
    internal Dictionary<string, NPC> GetAllSpouses(Farmer? who, bool all = true)
    {
        if (who == null)
            return new Dictionary<string, NPC>();

        var spouses = TryGetSpousesFromApi(Integrations.FreeLoveApi, who, all)
            ?? TryGetSpousesFromApi(Integrations.PolyamorySweetLoveApi, who, all);

        if (spouses != null && spouses.Count > 0)
            return spouses;

        var result = new Dictionary<string, NPC>();
        NPC? spouse = TryGetSpouse(who);
        if (spouse != null)
            result[spouse.Name] = spouse;

        return result;
        }

        private NPC? GetSelectedNpcSpouse(Farmer? who, FarmerPregnancyState? state, bool forceReselect = false)
        {
            if (who == null)
                return null;

            if (state != null
                && !forceReselect
                && state.SelectedSpouseDay == Game1.Date.TotalDays
                && !string.IsNullOrWhiteSpace(state.SelectedSpouseName))
            {
                var cached = Game1.getCharacterFromName(state.SelectedSpouseName);
                if (cached != null)
                    return cached;
            }

            var spouses = GetAllSpouses(who)
                .Where(pair => pair.Value != null && CanPregnancyOccurBetweenFarmerAndNpc(who, pair.Value))
                .ToDictionary(pair => pair.Key, pair => pair.Value);

            if (spouses.Count == 0)
                return null;

            NPC? selected = SelectWeightedRandomSpouse(who, spouses);

            if (selected != null && state != null)
            {
                state.SelectedSpouseName = selected.Name;
                state.SelectedSpouseDay = Game1.Date.TotalDays;
                WriteFarmerStateToModData(who, state);
            }

            return selected;
        }


        internal string? GetPlannedParenthoodPartnerForToday(bool forceRefresh = false)
        {
            if (!Context.IsWorldReady || !_hasPlannedParenthood || Integrations.PlannedParenthoodApi == null)
                return null;

            int today = Game1.Date.TotalDays;
            if (!forceRefresh && _plannedParenthoodPartnerCached && _plannedParenthoodPartnerDay == today)
                return _plannedParenthoodPartnerName;

            string? partner = null;
            try
            {
                partner = Integrations.PlannedParenthoodApi.GetPartnerTonight();
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Error resolving Planned Parenthood partner: {ex.Message}");
            }

            _plannedParenthoodPartnerDay = today;
            _plannedParenthoodPartnerName = partner;
            _plannedParenthoodPartnerCached = true;

            return partner;
        }

        // Resolver for determining which NPC spouse
        // Prio: 1) Planned Parenthood (player selection) 2) POE's weighted selection (uses POE odds)
        internal NPC? ResolveNpcPartnerForTonight(Farmer? who, FarmerPregnancyState? state, bool notifyFreeLove = false)
        {
            if (who == null)
                return null;

            state ??= GetOrCreateState(who);

            string? ppPartner = GetPlannedParenthoodPartnerForToday();

            NPC? selectedSpouse = null;

            if (!string.IsNullOrEmpty(ppPartner))
            {
                selectedSpouse = Game1.getCharacterFromName(ppPartner);
                if (selectedSpouse != null && state != null)
                {
                    bool shouldLog = state.SelectedSpouseDay != Game1.Date.TotalDays || state.SelectedSpouseName != ppPartner;
                    state.SelectedSpouseName = ppPartner;
                    state.SelectedSpouseDay = Game1.Date.TotalDays;
                    WriteFarmerStateToModData(who, state);
                    if (shouldLog)
                        this.LogDebuggingInfo($"ResolveNpcPartnerForTonight: Planned Parenthood selected {ppPartner}; POE odds still apply.");
                }
            }

            if (selectedSpouse == null)
            {
                selectedSpouse = GetSelectedNpcSpouse(who, state);
            }
            if (selectedSpouse != null && selectedSpouse.isAdoptionSpouse())
            {
                if (GetEffectiveAdoptionSpouseQuestionMode(who) == AdoptionSpouseQuestionMode.Additional &&
                    !ShouldAllowPregnancyForAdoptionSpouse(who))
                {
                    bool adoptionPossible = CanAdoptionOccur(who, selectedSpouse);
                    if (adoptionPossible)
                    {
                        bool rollForAdoption = Game1.random.NextDouble() < 0.5;
                        if (state != null)
                        {
                            state.ShouldAskAdoptionQuestion = rollForAdoption;
                            WriteFarmerStateToModData(who, state);
                        }
                        this.LogDebuggingInfo($"ResolveNpcPartnerForTonight: Adoption spouse {selectedSpouse.Name}, adoption possible, rolled {(rollForAdoption ? "Yes" : "No")} for adoption question");
                    }
                    else
                    {
                        if (state != null)
                        {
                            state.ShouldAskAdoptionQuestion = false;
                            WriteFarmerStateToModData(who, state);
                        }
                        this.LogDebuggingInfo($"ResolveNpcPartnerForTonight: Adoption spouse {selectedSpouse.Name}, but adoption not possible due to blocking conditions");
                    }
                }
            }

            return selectedSpouse;
        }

        private bool CanAdoptionOccur(Farmer? who, NPC? adoptionSpouse)
        {
            if (who == null || adoptionSpouse == null)
                return false;

            ModConfig config = GetConfig(who);
            if (!GetEffectiveFarmerCanReceiveQuestions(who))
            {
                this.LogDebuggingInfo($"Can Adoption Occur: Blocked - farmer cannot receive questions");
                return false;
            }
            if (HasAnyExistingPregnancy(who))
            {
                this.LogDebuggingInfo($"Can Adoption Occur: Blocked - existing pregnancy");
                return false;
            }
            var farmhouse = Utility.getHomeOfFarmer(who);
            int houseLevel = farmhouse?.upgradeLevel ?? 0;
            if (houseLevel < 2)
            {
                this.LogDebuggingInfo($"Can Adoption Occur: Blocked - house level {houseLevel} < 2");
                return false;
            }
            int cribStyle = farmhouse?.cribStyle.Value ?? 0;
            if (cribStyle <= 0)
            {
                this.LogDebuggingInfo($"Can Adoption Occur: Blocked - no crib (cribStyle={cribStyle})");
                return false;
            }
            int childCount = who.getChildrenCount();
            int effectiveMaxChildren = GetEffectiveMaxChildrenFromMods();
            if (childCount >= effectiveMaxChildren && !_hasHaveMoreKids)
            {
                this.LogDebuggingInfo($"Can Adoption Occur: Blocked - already have {childCount} children (max {effectiveMaxChildren} from FreeLove/PolySweet, HaveMoreKids: {_hasHaveMoreKids})");
                return false;
            }
            int minHearts = GetEffectiveMinHeartsFromMods(who);
            int currentHearts = GetSpouseHearts(who, adoptionSpouse);
            if (currentHearts < minHearts)
            {
                this.LogDebuggingInfo($"Can Adoption Occur: Blocked - hearts {currentHearts} < min required {minHearts}");
                return false;
            }

            return true;
        }

        private NPC? SelectWeightedRandomSpouse(Farmer who, Dictionary<string, NPC> spouses)
        {
            var weightedSpouses = spouses.Values
                .Where(spouse => spouse != null)
                .Select(spouse => (spouse, weight: GetSpouseSelectionWeight(who, spouse)))
                .Where(entry => entry.weight > 0)
                .ToList();

            if (weightedSpouses.Count == 0)
                return spouses.Values.FirstOrDefault();

            int totalWeight = weightedSpouses.Sum(entry => entry.weight);
            int roll = Game1.random.Next(1, totalWeight + 1);

            int cumulative = 0;
            foreach (var entry in weightedSpouses)
            {
                cumulative += entry.weight;
                if (roll <= cumulative)
                    return entry.spouse;
            }

            return weightedSpouses[weightedSpouses.Count - 1].spouse;
        }

        private int GetSpouseSelectionWeight(Farmer who, NPC spouse)
        {
            int hearts = GetSpouseHearts(who, spouse);
            int weight = Math.Max(1, hearts + 1);

            if (IsWeddingAnniversary(who, spouse))
                weight += 5;

            who.friendshipData.TryGetValue(spouse.Name, out var friendship);
            if (friendship != null)
            {
                if (friendship.TalkedToToday)
                    weight += 2;
                if (friendship.GiftsToday > 0)
                    weight += 3;
            }

            return weight;
        }

        private int GetSpouseHearts(Farmer who, NPC spouse)
        {
            return who.getFriendshipHeartLevelForNPC(spouse.Name);
        }


        private Dictionary<string, NPC>? TryGetSpousesFromApi(IFreeLoveAPI? api, Farmer? who, bool all)
        {
            if (api == null || who == null) return null;
            try
            {
                return api.GetSpouses(who, all);
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"FreeLove API error: {ex.Message}");
                return null;
            }
        }

        private Dictionary<string, NPC>? TryGetSpousesFromApi(IPolyamorySweetLoveAPI? api, Farmer? who, bool all)
        {
            if (api == null || who == null) return null;
            try
            {
                return api.GetSpouses(who, all);
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"PolyamorySweetLove API error: {ex.Message}");
                return null;
            }
        }

        internal NPC? TryGetSpouse(Farmer? who)
        {
            if (string.IsNullOrEmpty(who?.spouse))
                return null;
            return Game1.getCharacterFromName(who.spouse);
        }

        internal FarmerPregnancyState? GetOrCreateState(Farmer? who)
        {
            if (who == null)
                return null;

            return GetFarmerStateInternal(who);
        }

        internal NpcCycleState GetOrCreateNpcState(NPC spouse)
        {
            if (spouse == null)
                return new NpcCycleState();

            return GetNpcCycleStateInternal(spouse);
        }

        private bool CanFarmerBecomePregnant(Farmer? farmer)
        {
            if (farmer == null) return false;


            if (_hasPregnancyChoice)
            {
                var mode = GetEffectivePregnancyChoiceMode(farmer);
                return mode switch
                {
                    PregnancyChoiceMode.PlayerPregnant => true,
                    PregnancyChoiceMode.SpousePregnant => false,
                    PregnancyChoiceMode.AlwaysAdopt => false,
                    _ => !farmer.IsMale
                };
            }

            return !farmer.IsMale;
        }


        internal bool CanFarmerBecomePregnantWithPartner(Farmer? farmer, NPC? spouse)
        {
            if (farmer == null) return false;
            if (spouse != null && IsImpossiblePairingWithAllowedPregnancy(farmer, spouse))
            {
                return GetEffectiveImpossiblePairingTarget(farmer) == ImpossiblePairingPregnantTarget.Farmer;
            }

            return CanFarmerBecomePregnant(farmer);
        }

        internal bool CanFarmerGetOthersPregnant(Farmer? farmer)
        {
            if (farmer == null) return false;

            if (_hasPregnancyChoice)
            {
                var mode = GetEffectivePregnancyChoiceMode(farmer);
                return mode switch
                {
                    PregnancyChoiceMode.PlayerPregnant => false,
                    PregnancyChoiceMode.SpousePregnant => true,
                    PregnancyChoiceMode.AlwaysAdopt => false,
                    _ => farmer.IsMale
                };
            }


            return farmer.IsMale;
        }


        private bool CanFarmerGetOthersPregnantWithPartner(Farmer? farmer, NPC? spouse)
        {
            if (farmer == null) return false;
            if (spouse != null && IsImpossiblePairingWithAllowedPregnancy(farmer, spouse))
            {
                return GetEffectiveImpossiblePairingTarget(farmer) == ImpossiblePairingPregnantTarget.Partner;
            }

            return CanFarmerGetOthersPregnant(farmer);
        }


        private bool CanNpcBecomePregnantInImpossiblePairing(Farmer? farmer, NPC? spouse)
        {
            if (farmer == null || spouse == null) return false;

            if (!IsImpossiblePairingWithAllowedPregnancy(farmer, spouse))
                return false;

            return GetEffectiveImpossiblePairingTarget(farmer) == ImpossiblePairingPregnantTarget.Partner;
        }


        internal bool IsImpossiblePairingWithAllowedPregnancy(Farmer? farmer, NPC? spouse)
        {
            if (farmer == null || spouse == null) return false;

            if (farmer.isRoommate(spouse.Name) && GetEffectiveAllowRoommatePregnancies(farmer))
            {
                return true;
            }
            if (spouse.isAdoptionSpouse() &&
                GetEffectiveAdoptionSpouseQuestionMode(farmer) == AdoptionSpouseQuestionMode.AllowPregnancies)
            {
                return true;
            }

            bool sameSex = farmer.IsMale == IsNpcMale(spouse);
            if (sameSex && IsGayPregnancyEnabledByAnyMod())
            {
                return true;
            }

            return false;
        }

        internal bool ArePregnanciesWithFarmerPossible(Farmer? farmer)
        {
            if (farmer == null) return false;
            var overrides = GetFarmerOverrides(farmer);
            return ResolvePregnanciesWithFarmerPossible(overrides.PregnanciesWithFarmerPossible);
        }

        internal bool GetEffectiveFarmerCanReceiveQuestions(Farmer? farmer)
        {
            if (farmer == null) return true;
            var overrides = GetFarmerOverrides(farmer);
            return ResolveFarmerCanReceiveQuestions(overrides.FarmerCanReceiveQuestions,
                GetConfig(farmer).FarmerCanReceiveQuestions);
        }

        internal static bool ResolvePregnanciesWithFarmerPossible(bool? overrideValue)
            => overrideValue ?? true;

        internal static bool ResolveFarmerCanReceiveQuestions(bool? overrideValue, bool configValue)
            => overrideValue ?? configValue;

        private bool BothPlayersAllowQuestions(Farmer? farmer1, Farmer? farmer2)
        {
            if (farmer1 == null || farmer2 == null) return false;
            return GetEffectiveFarmerCanReceiveQuestions(farmer1) && GetEffectiveFarmerCanReceiveQuestions(farmer2);
        }

        internal bool BothPlayersAllowPregnancies(Farmer? farmer1, Farmer? farmer2)
        {
            if (farmer1 == null || farmer2 == null) return false;
            return ArePregnanciesWithFarmerPossible(farmer1) && ArePregnanciesWithFarmerPossible(farmer2);
        }

        internal bool CanPregnancyOccurBetweenFarmerAndNpc(Farmer? farmer, NPC spouse)
        {
            if (farmer == null || spouse == null) return false;

            var mode = GetEffectivePregnancyChoiceMode(farmer);

            if (_hasPregnancyChoice && mode == PregnancyChoiceMode.AlwaysAdopt)
                return false;
            if (IsImpossiblePairingWithAllowedPregnancy(farmer, spouse))
            {
                bool farmerCanBePregnant = CanFarmerBecomePregnantWithPartner(farmer, spouse);
                bool farmerCanImpregnate = CanFarmerGetOthersPregnantWithPartner(farmer, spouse);
                bool npcCanBePregnant = CanNpcBecomePregnantInImpossiblePairing(farmer, spouse);
                bool npcCanImpregnate = IsNpcMale(spouse);

                return (farmerCanBePregnant && npcCanImpregnate) || (npcCanBePregnant && farmerCanImpregnate);
            }

            if (_hasPregnancyChoice &&
                (mode == PregnancyChoiceMode.SpousePregnant || mode == PregnancyChoiceMode.PlayerPregnant))
            {
                return CanConceive(farmer, !IsNpcMale(spouse), IsNpcMale(spouse));
            }

            if (spouse.isAdoptionSpouse()) return true;

            bool sameSex = farmer.IsMale == (spouse.Gender == Gender.Male);
            if (sameSex) return false;

            return CanConceive(farmer, !IsNpcMale(spouse), IsNpcMale(spouse));
        }

        internal bool CanPregnancyOccurBetweenFarmers(Farmer? farmer1, Farmer? farmer2)
        {
            if (farmer1 == null || farmer2 == null) return false;
            bool sameSex = farmer1.IsMale == farmer2.IsMale;
            bool allowSameSexPregnancy = IsGayPregnancyEnabledByAnyMod();

            var mode1 = GetEffectivePregnancyChoiceMode(farmer1);
            var mode2 = GetEffectivePregnancyChoiceMode(farmer2);

            if (_hasPregnancyChoice &&
                (mode1 == PregnancyChoiceMode.AlwaysAdopt || mode2 == PregnancyChoiceMode.AlwaysAdopt))
                return false;

            if (_hasPregnancyChoice && mode1 != PregnancyChoiceMode.None && mode2 != PregnancyChoiceMode.None)
            {
                if ((mode1 == PregnancyChoiceMode.PlayerPregnant && mode2 == PregnancyChoiceMode.PlayerPregnant) ||
                    (mode1 == PregnancyChoiceMode.SpousePregnant && mode2 == PregnancyChoiceMode.SpousePregnant))
                {
                    if (sameSex && !allowSameSexPregnancy) return false;
                    return true;
                }
            }

            if (!_hasPregnancyChoice || (mode1 == PregnancyChoiceMode.VanillaBehavior &&
                                         mode2 == PregnancyChoiceMode.VanillaBehavior))
            {
                if (sameSex && !allowSameSexPregnancy) return false;
            }

            bool partner2CanBecomePregnant = CanFarmerBecomePregnant(farmer2);
            bool partner2CanGetOthersPregnant = CanFarmerGetOthersPregnant(farmer2);
            ApplySameSexPregnancyOverrides(sameSex, allowSameSexPregnancy,
                ref partner2CanBecomePregnant, ref partner2CanGetOthersPregnant);

            bool partner1CanBecomePregnant = CanFarmerBecomePregnant(farmer1);
            bool partner1CanGetOthersPregnant = CanFarmerGetOthersPregnant(farmer1);
            ApplySameSexPregnancyOverrides(sameSex, allowSameSexPregnancy,
                ref partner1CanBecomePregnant, ref partner1CanGetOthersPregnant);

            return CanConceive(farmer1, partner2CanBecomePregnant, partner2CanGetOthersPregnant)
                   || CanConceive(farmer2, partner1CanBecomePregnant, partner1CanGetOthersPregnant);
        }

        private bool CanConceive(Farmer? farmer, bool partnerCanBecomePregnant, bool partnerCanGetOthersPregnant)
        {
            if (farmer == null) return false;
            bool farmerPregnant = CanFarmerBecomePregnant(farmer) && partnerCanGetOthersPregnant;
            bool partnerPregnant = partnerCanBecomePregnant && CanFarmerGetOthersPregnant(farmer);
            return farmerPregnant || partnerPregnant;
        }

        internal static void ApplySameSexPregnancyOverrides(bool sameSex, bool allowSameSexPregnancy,
            ref bool partnerCanBecomePregnant, ref bool partnerCanGetOthersPregnant)
        {
            if (!sameSex || !allowSameSexPregnancy)
                return;

            partnerCanBecomePregnant = true;
            partnerCanGetOthersPregnant = true;
        }

        private static bool IsNpcMale(NPC npc) => npc.Gender == Gender.Male;

        internal bool ShouldApplyOdds() => Context.IsWorldReady;

        internal ModConfig GetConfig(Farmer? who)
        {
            if (who == null)
                return Config;

            if (!Context.IsMultiplayer)
                return Config;

            return BuildEffectiveConfig(who);
        }

        internal bool HasRequiredHearts(Farmer? who)
        {
            if (who == null) return false;
            bool isPlayerPlayer = IsPlayerPlayerCouple(who, out _);
            if (isPlayerPlayer) return true;

            int minHearts = GetEffectiveMinHeartsFromMods(who);
            if (minHearts <= 0) return true;
            var state = GetOrCreateState(who);
            var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
            var friendship = spouse != null && who.friendshipData.TryGetValue(spouse.Name, out var f)
                ? f
                : who.GetSpouseFriendship();
            return friendship == null || friendship.Points >= minHearts * 250;
        }

        internal bool IsPlayerPlayerCouple(Farmer? who, out Farmer? spouse)
        {
            spouse = null;
            if (who?.team == null) return false;

            var spouseId = who.team.GetSpouse(who.UniqueMultiplayerID);
            if (!spouseId.HasValue || spouseId.Value == 0)
                return false;

            spouse = Game1.GetPlayer(spouseId.Value);
            if (spouse == null && Game1.MasterPlayer?.UniqueMultiplayerID == spouseId.Value)
                spouse = Game1.MasterPlayer;

            return spouse != null;
        }

        internal int GetMaxChildren()
        {
            if (_hasHaveMoreKids)
                return int.MaxValue;

            if (Integrations.ChildrenTweaksApi != null)
            {
                try
                {
                    return Integrations.ChildrenTweaksApi.GetMaxChildren();
                }
                catch (Exception ex)
                {
                    this.LogDebuggingWarning($"API call failed: {ex.Message}");
                }
            }
            var reflectedMax = GetEffectiveMaxChildrenFromMods();
            if (reflectedMax > 2)
                return reflectedMax;

            return 2;
        }

        private bool IsSuitableHome(FarmHouse? home)
            => home != null && home.getChildrenCount() < GetMaxChildren() && home.upgradeLevel >= 2;

        internal bool HasAnyExistingPregnancy(Farmer? who)
        {
            if (who == null) return false;

            if (who.GetSpouseFriendship()?.NextBirthingDate != null)
                return true;

            foreach (var kvp in who.friendshipData.Pairs)
            {
                if (kvp.Value?.IsMarried() == true && kvp.Value.NextBirthingDate != null)
                    return true;
            }

            if (Game1.IsMultiplayer && who.team != null)
            {
                foreach (var pair in who.team.friendshipData.Pairs)
                {
                    if (pair.Value?.IsMarried() == true &&
                        pair.Key.Contains(who.UniqueMultiplayerID) &&
                        pair.Value.NextBirthingDate != null)
                        return true;
                }
            }

            return false;
        }

        internal bool CanPregnancyAttemptOccur(Farmer? who, bool isPlayerPlayer)
        {
            if (who == null || !HasRequiredHearts(who)) return false;
            if (ShouldSkipDueToPregnancyChoice(who)) return false;

            var state = GetOrCreateState(who);
            var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
            var spouseFriendship = spouse != null && who.friendshipData.TryGetValue(spouse.Name, out var f)
                ? f
                : who.GetSpouseFriendship();
            if (spouseFriendship?.NextBirthingDate != null) return false;

            return isPlayerPlayer ? CanPlayerPlayerPregnancyOccur(who) : CanPlayerNpcPregnancyOccur(who);
        }

        private bool CanPlayerPlayerPregnancyOccur(Farmer? who)
        {
            if (who == null || !IsPlayerPlayerCouple(who, out var spouse) || spouse == null) return false;
            if (!CanPregnancyOccurBetweenFarmers(who, spouse)) return false;

            if (!BothPlayersAllowQuestions(who, spouse)) return false;

            var hostHome = Game1.getLocationFromName(who.homeLocation.Value) as FarmHouse;
            var spouseHome = spouse.homeLocation != null
                ? Game1.getLocationFromName(spouse.homeLocation.Value) as FarmHouse
                : null;

            return IsSuitableHome(hostHome) || IsSuitableHome(spouseHome);
        }

        private bool CanPlayerNpcPregnancyOccur(Farmer? who)
        {
            if (who == null)
                return false;

            ModConfig config = GetConfig(who);
            bool roommateQuestionsEnabled = GetEffectiveEnableQuestionsForRoommates(who);
            var adoptionMode = GetEffectiveAdoptionSpouseQuestionMode(who);

            if (roommateQuestionsEnabled && who.hasRoommate())
            {
                NPC? roommate = TryGetSpouse(who);
                if (roommate != null && who.isRoommate(roommate.Name))
                    return true;
            }

            if (adoptionMode != AdoptionSpouseQuestionMode.Vanilla)
            {
                var spouse = TryGetSpouse(who);
                if (spouse != null && spouse.isAdoptionSpouse() && !ShouldAllowPregnancyForAdoptionSpouse(who))
                {
                    if (adoptionMode == AdoptionSpouseQuestionMode.Additional)
                    {
                        if (!config.AllowQuestionAtMaxChildren && who.getChildrenCount() >= GetMaxChildren())
                            return false;
                        if (!HasRequiredHearts(who))
                            return false;
                    }
                    return true;
                }
            }

            var spouses = GetAllSpouses(who);
            if (spouses.Count == 0)
                return false;

            bool hasEligibleSpouse = spouses.Values.Any(spouse =>
                spouse != null && CanPregnancyOccurBetweenFarmerAndNpc(who, spouse));
            if (!hasEligibleSpouse)
                return false;

            if (!config.AllowQuestionAtMaxChildren && who.getChildrenCount() >= GetMaxChildren())
                return false;

            return true;
        }

        internal void EnsureCycleInitializedForSeason(Farmer? who, FarmerPregnancyState state)
        {
            string currentSeason = Game1.currentSeason ?? "spring";
            if (IsCycleValidForSeason(state, currentSeason)) return;
            InitializeCycleForSeason(state, currentSeason, who?.Name ?? "unknown", "Farmer");
            if (who != null)
                WriteFarmerStateToModData(who, state);
        }

        internal void EnsureNpcCycleInitializedForSeason(NPC spouse, NpcCycleState state)
        {
            string currentSeason = Game1.currentSeason ?? "spring";
            if (IsCycleValidForSeason(state, currentSeason)) return;
            InitializeNpcCycleForSeason(state, currentSeason, spouse?.Name ?? "unknown");
            WriteNpcCycleStateToModData(spouse, state);
        }

        private bool IsCycleValidForSeason(FarmerPregnancyState state, string season)
            => state.CycleSeason == season
               && state.CycleOvulationDay is >= 1 and <= 28
               && state.CycleFertileDaysBefore.HasValue
               && state.CycleFertileDaysAfter.HasValue
               && state.CycleFertileChancePercent.HasValue;

        private bool IsCycleValidForSeason(NpcCycleState state, string season)
            => state.CycleSeason == season
               && state.CycleOvulationDay is >= 1 and <= 28
               && state.CycleFertileDaysBefore.HasValue
               && state.CycleFertileDaysAfter.HasValue
               && state.CycleFertileChancePercent.HasValue;

        private void InitializeCycleForSeason(FarmerPregnancyState state, string season, string name, string type)
        {
            var hostSettings = GetHostSettings();
            var (beforeMin, beforeMax, afterMin, afterMax) = GetFertileWindowParams(hostSettings.CycleFertileWindow);
            int minOvDay = beforeMax + 1;
            int maxOvDay = 28 - afterMax;

            int baseDay = state.CycleOvulationDay is >= 1 and <= 28
                ? Math.Clamp(state.CycleOvulationDay.Value + Game1.random.Next(-2, 3), minOvDay, maxOvDay)
                : Game1.random.Next(minOvDay, maxOvDay + 1);

            state.CycleOvulationDay = baseDay;
            state.CycleFertileDaysBefore = Game1.random.Next(beforeMin, beforeMax + 1);
            state.CycleFertileDaysAfter = Game1.random.Next(afterMin, afterMax + 1);

            var (minChance, maxChance) = GetFertileChanceRange(hostSettings.CycleFertileChance);
            state.CycleFertileChancePercent = Game1.random.Next(minChance, maxChance + 1);
            state.CycleSeason = season;

            Log.Trace($"Cycle pattern for {name} ({type}) in {season}: " +
                        $"ovulation={baseDay}, window=({state.CycleFertileDaysBefore} before / {state.CycleFertileDaysAfter} after), " +
                        $"fertile Chance={state.CycleFertileChancePercent}%");
        }

        private void InitializeNpcCycleForSeason(NpcCycleState state, string season, string name)
        {
            var hostSettings = GetHostSettings();
            var (beforeMin, beforeMax, afterMin, afterMax) = GetFertileWindowParams(hostSettings.CycleFertileWindow);
            int minOvDay = beforeMax + 1;
            int maxOvDay = 28 - afterMax;

            int baseDay = state.CycleOvulationDay is >= 1 and <= 28
                ? Math.Clamp(state.CycleOvulationDay.Value + Game1.random.Next(-2, 3), minOvDay, maxOvDay)
                : Game1.random.Next(minOvDay, maxOvDay + 1);

            state.CycleOvulationDay = baseDay;
            state.CycleFertileDaysBefore = Game1.random.Next(beforeMin, beforeMax + 1);
            state.CycleFertileDaysAfter = Game1.random.Next(afterMin, afterMax + 1);

            var (minChance, maxChance) = GetFertileChanceRange(hostSettings.CycleFertileChance);
            state.CycleFertileChancePercent = Game1.random.Next(minChance, maxChance + 1);
            state.CycleSeason = season;

            Log.Trace($"NPC cycle pattern for {name} in {season}: " +
                        $"ovulation={baseDay}, window=({state.CycleFertileDaysBefore} before / {state.CycleFertileDaysAfter} after), " +
                        $"fertile Chance={state.CycleFertileChancePercent}%");
        }

        private (int start, int end) GetCycleWindow(FarmerPregnancyState state)
        {
            var (beforeMin, _, _, _) = GetFertileWindowParams(GetHostSettings().CycleFertileWindow);
            int ovulation = state.CycleOvulationDay ?? (beforeMin + 5);
            int before = state.CycleFertileDaysBefore ?? beforeMin;
            int after = state.CycleFertileDaysAfter ?? beforeMin;
            return (Math.Max(1, ovulation - before), Math.Min(28, ovulation + after));
        }

        private (int start, int end) GetCycleWindow(NpcCycleState state)
        {
            var (beforeMin, _, _, _) = GetFertileWindowParams(GetHostSettings().CycleFertileWindow);
            int ovulation = state.CycleOvulationDay ?? (beforeMin + 5);
            int before = state.CycleFertileDaysBefore ?? beforeMin;
            int after = state.CycleFertileDaysAfter ?? beforeMin;
            return (Math.Max(1, ovulation - before), Math.Min(28, ovulation + after));
        }

        private bool TryGetCycleWindow(Farmer? who, FarmerPregnancyState state, out int fertileStart,
            out int fertileEnd)
        {
            fertileStart = fertileEnd = 0;
            if (state == null) return false;

            EnsureCycleInitializedForSeason(who, state);
            (fertileStart, fertileEnd) = GetCycleWindow(state);
            return true;
        }

        private bool TryGetNpcCycleWindow(NpcCycleState state, out int fertileStart, out int fertileEnd)
        {
            fertileStart = fertileEnd = 0;
            if (state == null) return false;

            (fertileStart, fertileEnd) = GetCycleWindow(state);
            return true;
        }

        internal bool IsTodayInFertileWindow(Farmer? who, FarmerPregnancyState state)
            => TryGetCycleWindow(who, state, out int start, out int end) && IsTodayInRange(start, end);

        internal bool IsTodayInNpcFertileWindow(NpcCycleState state)
            => TryGetNpcCycleWindow(state, out int start, out int end) && IsTodayInRange(start, end);

        private static bool IsTodayInRange(int start, int end)
            => Game1.dayOfMonth >= start && Game1.dayOfMonth <= end;

        private int ComputeCycleChance(Farmer? who, bool isPlayerPlayer)
        {
            var config = GetConfig(who);
            if (!CanFarmerBecomePregnant(who))
                return GetCycleBaseChancePercent(config.CycleBaseChance);

            var state = GetOrCreateState(who);
            if (state == null || !TryGetCycleWindow(who, state, out int start, out int end))
                return GetCycleBaseChancePercent(config.CycleBaseChance);

            bool fertile = IsTodayInRange(start, end);
            int chance = state.CycleFertileChancePercent ?? GetDefaultFertileChance();
            return fertile ? Math.Clamp(chance, 0, 100) : GetCycleBaseChancePercent(config.CycleBaseChance);
        }

        private int ComputeNpcCycleChance(NPC spouse)
        {
            var hostSettings = GetHostSettings();
            var state = GetOrCreateNpcState(spouse);
            EnsureNpcCycleInitializedForSeason(spouse, state);

            if (!TryGetNpcCycleWindow(state, out int start, out int end))
                return GetCycleBaseChancePercent(hostSettings.CycleBaseChance);

            bool fertile = IsTodayInRange(start, end);
            int chance = state.CycleFertileChancePercent ?? GetDefaultFertileChance();
            return fertile ? Math.Clamp(chance, 0, 100) : GetCycleBaseChancePercent(hostSettings.CycleBaseChance);
        }

        private int GetDefaultFertileChance()
        {
            var (min, max) = GetFertileChanceRange(GetHostSettings().CycleFertileChance);
            return (min + max) / 2;
        }

        private static (int beforeMin, int beforeMax, int afterMin, int afterMax) GetFertileWindowParams(
            FertileWindowSize size)
            => size switch
            {
                FertileWindowSize.Realistic => (2, 3, 2, 3),
                FertileWindowSize.Longer => (3, 5, 3, 5),
                FertileWindowSize.ExtraLong => (4, 7, 4, 7),
                _ => (2, 3, 2, 3)
            };

        private static (int minChance, int maxChance) GetFertileChanceRange(FertileChanceLevel level)
            => level switch
            {
                FertileChanceLevel.Realistic => (20, 35),
                FertileChanceLevel.Likely => (33, 55),
                FertileChanceLevel.VeryFertile => (50, 70),
                _ => (20, 35)
            };

        private static int GetCycleBaseChancePercent(CycleBaseChance choice)
            => choice switch
            {
                CycleBaseChance.None => 0,
                CycleBaseChance.VeryUnlikely => 1,
                CycleBaseChance.Low => 5,
                _ => 1
            };

        private int GetJitteredNormalRngPercent(Farmer? who)
        {
            var config = GetConfig(who);
            var dailyRandom = new Random((int)Game1.uniqueIDForThisGame + (int)Game1.Date.TotalDays + 777);
            return Math.Clamp(config.NormalRngPercent + dailyRandom.Next(-5, 6), 0, 100);
        }

        internal int GetPregnancySuccessPercent(Farmer? who, bool isPlayerPlayer)
        {
            var config = GetConfig(who);
            return config.Mode switch
            {
                PregnancyMode.NormalRng => GetJitteredNormalRngPercent(who),
                PregnancyMode.Incremental => GetIncrementalPercent(who),
                PregnancyMode.Cycle => GetCyclePercent(who, isPlayerPlayer),
                _ => config.NormalRngPercent
            };
        }

        private int GetIncrementalPercent(Farmer? who)
        {
            var config = GetConfig(who);
            var state = GetOrCreateState(who);
            if (state == null) return config.NormalRngPercent;

            int current = state.IncrementalCurrentPercent ?? config.IncrementalStartPercent;
            state.IncrementalCurrentPercent = Math.Clamp(current, 0, 100);
            WriteFarmerStateToModData(who, state);
            return state.IncrementalCurrentPercent.Value;
        }

        private int GetCyclePercent(Farmer? who, bool isPlayerPlayer)
        {
            if (!isPlayerPlayer && who != null)
            {
                var state = GetOrCreateState(who);
                var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                if (spouse != null && !spouse.isAdoptionSpouse())
                {
                    if (CanNpcBecomePregnantInImpossiblePairing(who, spouse) && CanPregnancyOccurBetweenFarmerAndNpc(who, spouse))
                        return ComputeNpcCycleChance(spouse);
                }
            }

            return who != null ? ComputeCycleChance(who, isPlayerPlayer) : GetConfig(who).NormalRngPercent;
        }

        internal void AfterRoll(Farmer? who, bool isPlayerPlayer, bool success)
        {
            var config = GetConfig(who);
            if (config.Mode != PregnancyMode.Incremental) return;

            var state = GetOrCreateState(who);
            if (state == null) return;

            if (success)
                state.IncrementalCurrentPercent = config.IncrementalStartPercent;
            else
            {
                int current = state.IncrementalCurrentPercent ?? config.IncrementalStartPercent;
                state.IncrementalCurrentPercent = Math.Clamp(current + config.IncrementalStepPercent, 0,
                    config.IncrementalMaxPercent);
            }

            WriteFarmerStateToModData(who, state);
        }

        internal void RecordQuestionAsked(Farmer? who, bool isPlayerPlayer)
        {
            if (who == null) return;
            var state = GetOrCreateState(who);
            if (state == null) return;

            state.LastAskedTotalDays = Game1.Date.TotalDays;

            if (GetConfig(who).Mode != PregnancyMode.Cycle)
            {
                WriteFarmerStateToModData(who, state);
                return;
            }

            if (!isPlayerPlayer && who.IsMale)
            {
                var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                if (spouse != null && !IsNpcMale(spouse) && !spouse.isAdoptionSpouse())
                {
                    var npcState = GetOrCreateNpcState(spouse);
                    EnsureNpcCycleInitializedForSeason(spouse, npcState);
                    if (IsTodayInNpcFertileWindow(npcState))
                    {
                        npcState.LastCycleFertileAskYear = Game1.year;
                        WriteNpcCycleStateToModData(spouse, npcState);
                        WriteFarmerStateToModData(who, state);
                        return;
                    }
                }
            }

            if (IsTodayInFertileWindow(who, state))
                state.LastCycleFertileAskYear = Game1.year;

            WriteFarmerStateToModData(who, state);
        }

        internal bool ShouldForceCycleAskThisYear(Farmer? who, FarmerPregnancyState state)
        {
            if (who == null || GetConfig(who).Mode != PregnancyMode.Cycle || state == null)
                return false;

            int currentYear = Game1.year;
            bool isPlayerPlayer = IsPlayerPlayerCouple(who, out _);

            if (!isPlayerPlayer && who.IsMale)
            {
                var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                if (spouse != null && !IsNpcMale(spouse) && !spouse.isAdoptionSpouse())
                {
                    var npcState = GetOrCreateNpcState(spouse);
                    EnsureNpcCycleInitializedForSeason(spouse, npcState);
                    return npcState.LastCycleFertileAskYear != currentYear;
                }
            }

            return state.LastCycleFertileAskYear != currentYear;
        }

        internal double ComputeAskChanceToday(Farmer? who, FarmerPregnancyState state, bool isPlayerPlayer = false)
        {
            var config = GetConfig(who);
            int hearts = isPlayerPlayer ? 14 : GetSpouseHearts(who, state);
            double chancePercent = CalculateBaseAskChance(who, hearts, isPlayerPlayer);

            chancePercent += GetAskChanceJitter(who, isPlayerPlayer);

            if (config.BoostChanceOnSpecialDays && IsSpecialDayForBoost(who, isPlayerPlayer))
                chancePercent *= 2.0;

            return Math.Clamp(chancePercent, 0.0, 100.0) / 100.0;
        }

        private int GetSpouseHearts(Farmer? who, FarmerPregnancyState? state)
        {
            if (who == null)
                return 0;

            var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
            if (spouse != null)
                return GetSpouseHearts(who, spouse);

            return (who.GetSpouseFriendship()?.Points ?? 0) / 250;
        }


        internal int GetCurrentSpouseHearts(Farmer? who)
        {
            if (who == null)
                return 0;

            var state = GetOrCreateState(who);
            return GetSpouseHearts(who, state);
        }

        private double CalculateBaseAskChance(Farmer? who, int hearts, bool isPlayerPlayer)
        {
            var config = GetConfig(who);

            if (isPlayerPlayer)
            {
                int minChance = Math.Clamp(config.AskChanceAtMinHeartsPercent, 0, 100);
                int maxChance = Math.Clamp(config.AskChanceAtMaxHeartsPercent, minChance, 100);

                var dailyRandom = new Random((int)Game1.uniqueIDForThisGame + (int)Game1.Date.TotalDays + 12345);
                return dailyRandom.Next(minChance, maxChance + 1);
            }

            int minHearts = Math.Clamp(GetEffectiveMinHeartsFromMods(who), 0, 14);

            double t = hearts <= minHearts ? 0.0
                : hearts >= 14 || minHearts >= 14 ? 1.0
                : (hearts - minHearts) / (double)(14 - minHearts);

            int minChanceNpc = Math.Clamp(config.AskChanceAtMinHeartsPercent, 0, 100);
            int maxChanceNpc = Math.Clamp(config.AskChanceAtMaxHeartsPercent, minChanceNpc, 100);

            return minChanceNpc + (maxChanceNpc - minChanceNpc) * t;
        }

        private int GetAskChanceJitter(Farmer? who, bool isPlayerPlayer)
        {
            var config = GetConfig(who);
            int jitter = Math.Max(0, isPlayerPlayer
                ? config.AskChanceDailyJitterPercentPlayerPlayer
                : config.AskChanceDailyJitterPercent);

            if (jitter <= 0) return 0;

            long farmerId = who?.UniqueMultiplayerID ?? 0;
            int seed = (int)Game1.uniqueIDForThisGame + (int)Game1.Date.TotalDays + (int)(farmerId % int.MaxValue) + 54321;
            var dailyRandom = new Random(seed);

            return dailyRandom.Next(-jitter, jitter + 1);
        }

        internal void SchedulePregnancyQuestion(Farmer? who, bool isPlayerPlayer, bool isConfirmation = false)
        {
            if (!Context.IsMainPlayer) return;
            if (who == null) return;
            if (IsHaveMoreKidsIntegrationActive()) return;

            var state = GetOrCreateState(who);
            if (state != null && state.LastAskedTotalDays == Game1.Date.TotalDays)
                return;

            string? partnerName = null;

            if (isPlayerPlayer)
            {
                if (!IsPlayerPlayerCouple(who, out var spouse) || spouse == null)
                    return;

                if (who.UniqueMultiplayerID > spouse.UniqueMultiplayerID)
                    return;

                partnerName = spouse.Name;
            }

            if (!isPlayerPlayer && state != null)
            {
                var npcSpouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                partnerName = npcSpouse?.Name;
            }

            ScheduleQuestionForTonight(who, partnerName, isPlayerPlayer);

            int which = isPlayerPlayer ? 3 : 1;
            var scheduledQuestion = new ScheduledQuestion
            {
                FarmerId = who.UniqueMultiplayerID,
                PartnerName = partnerName,
                IsPlayerPlayer = isPlayerPlayer
            };

            if (who.UniqueMultiplayerID != Game1.player.UniqueMultiplayerID)
            {
                SendFarmhandQuestionOverride(who.UniqueMultiplayerID, scheduledQuestion, which, isConfirmation);
                this.LogDebuggingInfo($"Scheduled farmhand question override for {who.Name} ({who.UniqueMultiplayerID}), which={which}, confirmation={isConfirmation}");
                return;
            }

            _isConfirmationQuestion = isConfirmation;
            Game1.farmEventOverride = new QuestionEvent(which);
        }

        private int GetSeasonIndex(string? season)
            => season?.ToLowerInvariant() switch
            {
                "spring" => 0,
                "summer" => 1,
                "fall" => 2,
                "winter" => 3,
                _ => 0
            };

        private bool IsWeddingAnniversary(Farmer? who)
            => who != null && !string.IsNullOrEmpty(who.spouse) &&
               IsWeddingAnniversary(who, Game1.getCharacterFromName(who.spouse));

        private bool IsWeddingAnniversary(Farmer who, NPC? spouse)
        {
            if (spouse == null)
                return false;

            who.friendshipData.TryGetValue(spouse.Name, out var friendship);
            var wedding = friendship?.WeddingDate;
            if (wedding == null || Game1.Date.TotalDays <= wedding.TotalDays) return false;
            return wedding.Season.ToString().ToLower() == Game1.currentSeason && wedding.DayOfMonth == Game1.dayOfMonth;
        }

        private bool IsSpouseBirthday(Farmer? who)
            => who != null && !string.IsNullOrEmpty(who.spouse) &&
               IsSpouseBirthday(Game1.getCharacterFromName(who.spouse));

        private bool IsSpouseBirthday(NPC? spouse)
            => spouse != null && spouse.Birthday_Season == Game1.currentSeason &&
               spouse.Birthday_Day == Game1.dayOfMonth;

        private bool IsSpecialDayForBoost(Farmer? who, bool isPlayerPlayer = false)
        {
            if (isPlayerPlayer) return false;
            if (who == null) return false;

            var state = GetOrCreateState(who);
            var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);

            if (spouse != null)
            {
                if (IsSpouseBirthday(spouse)) return true;
                if (IsWeddingAnniversary(who, spouse)) return true;
            }

            if (Game1.currentSeason == "spring" && Game1.dayOfMonth == 24) return true;
            if (Game1.currentSeason == "summer" && Game1.dayOfMonth == 28) return true;
            return false;
        }


        internal void RegisterHaveMoreKidsIntegration()
        {
            if (Integrations.HaveMoreKidsApi == null)
                return;


            Integrations.HaveMoreKidsApi.SetPregnancyChanceDelegate(
                ModManifest,
                GetPregnancyChanceForHMK
            );


            Integrations.HaveMoreKidsApi.SetNPCNewChildQuestionDelegate(
                ModManifest,
                GetNPCChildQuestionForHMK
            );


            Integrations.HaveMoreKidsApi.SetPlayerNewChildQuestionDelegate(
                ModManifest,
                GetPlayerChildQuestionForHMK
            );

            this.LogDebuggingInfo("HMK integration active: HMK schedules questions; POE supplies odds and respects Planned Parenthood partner selection.");
        }

        private float? GetPregnancyChanceForHMK(string pregnancyType)
        {
            var config = GetConfig(Game1.player);
            if (!config.EnableMod)
                return null;

            var who = Game1.player;
            if (who == null)
                return null;

            if (config.AllowSurpriseQuestions && HasAnyExistingPregnancy(who))
                return 0f;

            bool isPlayerPlayer = pregnancyType.Contains(":1", StringComparison.Ordinal);

            bool oddsEnabled = isPlayerPlayer
                ? config.EnablePregnancyOddsForPlayerPlayer
                : config.EnablePregnancyOddsForPlayerNPC;

            if (!oddsEnabled)
                return null;


            if (!isPlayerPlayer && !HasRequiredHearts(who))
                return 0f;


            var state = GetOrCreateState(who);

            if (isPlayerPlayer)
            {
                if (IsPlayerPlayerCouple(who, out var playerSpouse) && playerSpouse != null)
                {
                    if (!CanPregnancyOccurBetweenFarmers(who, playerSpouse))
                        return 0f;
                }
            }
            else
            {
                var spouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
                if (spouse != null)
                {
                    if (spouse.isAdoptionSpouse())
                        return null;

                    if (!CanPregnancyOccurBetweenFarmerAndNpc(who, spouse))
                        return 0f;
                }
            }


            if (config.TryingForBabyMode == TryingMode.AskOnceThenPassive && state != null)
            {
                if (!state.IsTryingForBaby)
                {
                    StartTrying(who, state);
                    return 0f;
                }
            }


            int chancePercent = GetPregnancySuccessPercent(who, isPlayerPlayer);
            chancePercent = Math.Clamp(chancePercent, 0, 100);

            float chance = chancePercent / 100f;

            this.LogDebuggingInfo($"HMK: Type={pregnancyType}, PlayerxPlayer={isPlayerPlayer}, Mode={config.Mode}, Chance={chancePercent}%");

            return chance;
        }


        private Dialogue? GetNPCChildQuestionForHMK(NPC spouse)
        {
            var config = GetConfig(Game1.player);
            if (!config.EnableMod)
                return null;

            string? questionText = null;

            if (config.QuestionModePlayerNPC == SimpleQuestionMode.Custom)
            {
                var (slotIndex, selectedText) = SelectQuestionSlot(isPlayerPlayer: false, who: Game1.player);
                if (!string.IsNullOrWhiteSpace(selectedText))
                {
                    string contextLabel = $"NpcQuestions[{slotIndex}] (HMK)";
                    if (TryFormatQuestionText(selectedText, new object[] { Game1.player?.displayName ?? "" },
                            contextLabel, out var formatted, out var error))
                    {
                        questionText = formatted;
                    }
                    else
                    {
                        Log.Warn($"[{contextLabel}] Format failed: {error}. Remember to escape brackets and quotes. Using vanilla question.");
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(questionText))
            {
                string translationKey = spouse.isAdoptionSpouse()
                    ? "Strings\\Events:HaveBabyQuestion_Adoption"
                    : "Strings\\Events:HaveBabyQuestion";
                questionText = Game1.content.LoadString(translationKey, Game1.player?.Name ?? "");
            }

            try
            {
                return new Dialogue(spouse, null, questionText);
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"Failed to create NPC question: {ex.Message}");
                return null;
            }
        }

        private string? GetPlayerChildQuestionForHMK(long askingPlayerId)
        {
            var askingPlayer = Game1.GetPlayer(askingPlayerId);
            var config = GetConfig(askingPlayer);
            if (!config.EnableMod)
                return null;

            string? questionText = null;

            if (config.QuestionModePlayerPlayer == SimpleQuestionMode.Custom)
            {
                var (slotIndex, selectedText) = SelectQuestionSlot(isPlayerPlayer: true, who: askingPlayer);
                if (!string.IsNullOrWhiteSpace(selectedText))
                {
                    string receiverName = Game1.player?.displayName ?? Game1.player?.Name ?? "";
                    string spouseName = askingPlayer?.displayName ?? askingPlayer?.Name ?? "";
                    string contextLabel = $"Player Questions[{slotIndex}] (HMK)";

                    if (TryFormatQuestionText(selectedText, new object[] { receiverName, spouseName },
                            contextLabel, out var formatted, out var error))
                    {
                        questionText = formatted;
                    }
                    else
                    {
                        Log.Warn($"[{contextLabel}] Format failed: {error}. Remember to escape brackets and quotes. Using vanilla question.");
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(questionText))
            {
                var receiver = Game1.player;
                bool sameGender = askingPlayer != null && receiver != null && askingPlayer.IsMale == receiver.IsMale;
                string translationKey = sameGender
                    ? "Strings\\Events:HavePlayerBabyQuestion_Adoption"
                    : "Strings\\Events:HavePlayerBabyQuestion";
                questionText = Game1.content.LoadString(translationKey, askingPlayer?.displayName ?? "");
            }

            return questionText;
        }


        internal void EnsureQuestionSlots(ModConfig config)
        {
            EnsureListSize(config.NpcQuestions, 16);
            EnsureListSize(config.PlayerQuestions, 16);
        }

        private static void EnsureListSize(List<QuestionSlot> list, int size)
        {
            while (list.Count < size) list.Add(new QuestionSlot());
            if (list.Count > size) list.RemoveRange(size, list.Count - size);
            for (int i = 0; i < size; i++) list[i] ??= new QuestionSlot();
        }

        internal bool HasAnyEnabledCustomQuestions(bool isPlayerPlayer, Farmer? who)
        {
            var config = GetConfig(who);
            var slots = isPlayerPlayer ? config.PlayerQuestions : config.NpcQuestions;

            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.Enabled && !string.IsNullOrWhiteSpace(slot.Text) &&
                    IsSlotValid(slot, i, isPlayerPlayer, who))
                {
                    return true;
                }
            }
            return false;
        }




        internal FarmerPregnancyState? GetOrCreateStatePublic(Farmer farmer)
            => GetOrCreateState(farmer);


        internal NpcCycleState? GetOrCreateNpcStatePublic(NPC spouse)
            => spouse != null ? GetOrCreateNpcState(spouse) : null;


        internal int GetPregnancySuccessPercentPublic(Farmer farmer, bool isPlayerPlayer)
            => GetPregnancySuccessPercent(farmer, isPlayerPlayer);


        internal bool IsTodayInFertileWindowPublic(Farmer farmer, FarmerPregnancyState state)
            => IsTodayInFertileWindow(farmer, state);


        internal (int start, int end) GetCycleWindowPublic(FarmerPregnancyState state)
            => GetCycleWindow(state);


        internal (int start, int end) GetNpcCycleWindowPublic(NpcCycleState state)
            => GetCycleWindow(state);


        internal bool GetEffectiveFarmerCanReceiveQuestionsPublic(Farmer farmer)
            => GetEffectiveFarmerCanReceiveQuestions(farmer);


        internal bool ArePregnanciesWithFarmerPossiblePublic(Farmer farmer)
            => ArePregnanciesWithFarmerPossible(farmer);


        internal double ComputeAskChanceTodayPublic(Farmer farmer, FarmerPregnancyState state, bool isPlayerPlayer)
            => ComputeAskChanceToday(farmer, state, isPlayerPlayer);

    }
}
