using System.Linq;
using StardewValley;
using StardewValley.GameData;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded
{
internal sealed partial class PregnancyManager
{
        private string? SelectQuestionText(bool isPlayerPlayer, Farmer? who = null)
        {
            var (index, text) = SelectQuestionSlot(isPlayerPlayer, who);
            return text;
        }

        internal (int index, string? text) SelectQuestionSlot(bool isPlayerPlayer, Farmer? who = null)
        {
            var config = GetConfig(who);
            var slots = isPlayerPlayer ? config.PlayerQuestions : config.NpcQuestions;

            var valid = new List<(int index, string text)>();
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.Enabled && !string.IsNullOrWhiteSpace(slot.Text) &&
                    IsSlotValid(slot, i, isPlayerPlayer, who))
                {
                    valid.Add((i, slot.Text));
                }
            }

            if (valid.Count == 0)
                return (-1, null);

            var selected = valid[Game1.random.Next(valid.Count)];
            return selected;
        }


        private bool IsSlotValid(QuestionSlot slot, int slotIndex, bool isPlayerPlayer, Farmer? who)
        {
            return CheckConditionForSlot(slot, isPlayerPlayer, who);
        }

        private bool CheckConditionForSlot(QuestionSlot slot, bool isPlayerPlayer, Farmer? who)
        {
            return CheckConditionForSlot(slot.Condition, slot.Season, slot.Festival, slot.Weather, slot.Weekday,
                slot.EventId, slot.MailFlag, slot.CustomGSQ, slot.Achievement, slot.MinHeartLevel, slot.ExactHeartLevel,
                isPlayerPlayer, who);
        }

        private string GetFestivalSeasonDay(FestivalChoice festival) => festival switch
        {
            FestivalChoice.EggFestival => "spring 13",
            FestivalChoice.FlowerDance => "spring 24",
            FestivalChoice.Luau => "summer 11",
            FestivalChoice.MoonlightJellies => "summer 28",
            FestivalChoice.StardewValleyFair => "fall 16",
            FestivalChoice.SpiritsEve => "fall 27",
            FestivalChoice.FestivalOfIce => "winter 8",
            FestivalChoice.FeastOfWinterStar => "winter 25",
            FestivalChoice.NightMarket => "winter 15 winter 16 winter 17",
            FestivalChoice.DesertFestival => "spring 15 spring 16 spring 17",
            FestivalChoice.TroutDerby => "summer 20 summer 21",
            FestivalChoice.SquidFest => "winter 12 winter 13",
            _ => ""
        };

        private bool IsFestivalActive(FestivalChoice festival)
        {
            string seasonDay = GetFestivalSeasonDay(festival);
            if (string.IsNullOrEmpty(seasonDay)) return false;
            return TryCheckGSQ($"SEASON_DAY {seasonDay}");
        }

        private bool IsAnyPassiveFestivalActive()
            => IsFestivalActive(FestivalChoice.NightMarket) || IsFestivalActive(FestivalChoice.DesertFestival)
                                                            || IsFestivalActive(FestivalChoice.TroutDerby) ||
                                                            IsFestivalActive(FestivalChoice.SquidFest);

        private bool HasGiftedSpouseToday(Farmer? who, NPC? spouse = null)
        {
            if (who == null) return false;
            if (spouse != null)
            {
                who.friendshipData.TryGetValue(spouse.Name, out var friendship);
                return friendship?.GiftsToday > 0;
            }

            var defaultFriendship = who.GetSpouseFriendship();
            return defaultFriendship?.GiftsToday > 0;
        }

        private bool HasTalkedToSpouseToday(Farmer? who, NPC? spouse = null)
        {
            if (who == null) return false;
            if (spouse != null)
            {
                who.friendshipData.TryGetValue(spouse.Name, out var friendship);
                if (friendship?.TalkedToToday == true) return true;
                return who.hasPlayerTalkedToNPC(spouse.Name);
            }

            var defaultFriendship = who.GetSpouseFriendship();
            if (defaultFriendship?.TalkedToToday == true) return true;
            return !string.IsNullOrEmpty(who.spouse) && who.hasPlayerTalkedToNPC(who.spouse);
        }

        private bool TryCheckGSQ(string gsq)
        {
            try
            {
                return GameStateQuery.CheckConditions(gsq);
            }
            catch (Exception ex)
            {
                this.LogDebuggingWarning($"GSQ failed: '{gsq}' ({ex.GetType().Name}): {ex.Message}");
                return false;
            }
        }

        private bool CheckConditionForSlot(
            PredefinedGSQ condition, SeasonChoice season, FestivalChoice festival, WeatherChoice weather,
            WeekdayChoice weekday, string eventId, string mailFlag, string customGsq, AchievementChoice achievement,
            int minHeartLevel, int exactHeartLevel, bool isPlayerPlayer, Farmer? who)
        {
            string playerArg = isPlayerPlayer ? "Any" : "Current";
            NPC? resolvedSpouse = null;
            if (!isPlayerPlayer && who != null)
            {
                var state = GetOrCreateState(who);
                resolvedSpouse = ResolveNpcPartnerForTonight(who, state, notifyFreeLove: false);
            }

            return condition switch
            {
                PredefinedGSQ.None => true,
                PredefinedGSQ.SpouseBirthday => isPlayerPlayer || IsSpouseBirthday(resolvedSpouse),
                PredefinedGSQ.GiftedToday => isPlayerPlayer || HasGiftedSpouseToday(who, resolvedSpouse),
                PredefinedGSQ.TalkedToday => isPlayerPlayer || HasTalkedToSpouseToday(who, resolvedSpouse),
                PredefinedGSQ.Anniversary => isPlayerPlayer || (who != null && resolvedSpouse != null && IsWeddingAnniversary(who, resolvedSpouse)),
                PredefinedGSQ.SeenEventId => string.IsNullOrWhiteSpace(eventId) ||
                                             TryCheckGSQ($"PLAYER_HAS_SEEN_EVENT {playerArg} {eventId.Trim()}"),
                PredefinedGSQ.CurrentSeason => Game1.currentSeason == season.ToString().ToLower(),
                PredefinedGSQ.CurrentFestival => IsFestivalActive(festival),
                PredefinedGSQ.Weather => TryCheckGSQ($"WEATHER Here {weather}"),
                PredefinedGSQ.Weekday => TryCheckGSQ($"DAY_OF_WEEK {weekday}"),
                PredefinedGSQ.PlayerHasMailFlag => string.IsNullOrWhiteSpace(mailFlag) ||
                                                   TryCheckGSQ($"PLAYER_HAS_MAIL {playerArg} {mailFlag}"),
                PredefinedGSQ.PlayerHasChildren => TryCheckGSQ($"PLAYER_HAS_CHILDREN {playerArg}"),
                PredefinedGSQ.PlayerHasNoChildren => TryCheckGSQ($"!PLAYER_HAS_CHILDREN {playerArg}"),
                PredefinedGSQ.CustomGSQ => string.IsNullOrWhiteSpace(customGsq) || TryCheckGSQ(customGsq),
                PredefinedGSQ.PlayerHasAchievement => TryCheckGSQ(
                    $"PLAYER_HAS_ACHIEVEMENT {playerArg} {(int)achievement}"),
                PredefinedGSQ.HighHearts => isPlayerPlayer || CheckSpouseHearts(who, 12, resolvedSpouse),
                PredefinedGSQ.MinHeartLevel => isPlayerPlayer || CheckSpouseHearts(who, minHeartLevel, resolvedSpouse),
                PredefinedGSQ.ExactHeartLevel => isPlayerPlayer || CheckSpouseHeartsExact(who, exactHeartLevel, resolvedSpouse),
                PredefinedGSQ.FestivalActive => TryCheckGSQ(
                    "SEASON_DAY spring 13 spring 24 summer 11 summer 28 fall 16 fall 27 winter 8 winter 25"),
                PredefinedGSQ.WeatherRain => TryCheckGSQ("WEATHER Here Rain Storm"),
                PredefinedGSQ.Weekend => TryCheckGSQ("DAY_OF_WEEK Saturday Sunday"),
                PredefinedGSQ.IsCommunityCenterComplete => TryCheckGSQ("IS_COMMUNITY_CENTER_COMPLETE"),
                PredefinedGSQ.IsJojaMartComplete => TryCheckGSQ("IS_JOJA_MART_COMPLETE"),
                _ => true
            };
        }

        private bool CheckSpouseHearts(Farmer? who, int minHearts, NPC? spouse = null)
        {
            if (who == null) return false;
            int points;
            if (spouse != null)
            {
                who.friendshipData.TryGetValue(spouse.Name, out var friendship);
                points = friendship?.Points ?? 0;
            }
            else
            {
                if (string.IsNullOrEmpty(who.spouse)) return false;
                points = who.GetSpouseFriendship()?.Points ?? 0;
            }

            return points >= minHearts * 250;
        }

        private bool CheckSpouseHeartsExact(Farmer? who, int exactHearts, NPC? spouse = null)
        {
            if (who == null) return false;
            int points;
            if (spouse != null)
            {
                who.friendshipData.TryGetValue(spouse.Name, out var friendship);
                points = friendship?.Points ?? 0;
            }
            else
            {
                if (string.IsNullOrEmpty(who.spouse)) return false;
                points = who.GetSpouseFriendship()?.Points ?? 0;
            }

            return points >= exactHearts * 250 && points < (exactHearts + 1) * 250;
        }
    }
}
