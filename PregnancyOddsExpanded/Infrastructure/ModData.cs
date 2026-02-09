using System.Collections.Generic;

namespace PregnancyOddsExpanded.Infrastructure;

internal enum SimpleQuestionMode
{
    Vanilla,
    Custom
}

internal enum PregnancyMode
{
    NormalRng,
    Incremental,
    Cycle
}

internal enum TryingMode
{
    AskAtNight,
    AskOnceThenPassive
}

internal enum PregnancyChoiceMode
{
    None,
    VanillaBehavior,
    SpousePregnant,
    PlayerPregnant,
    AlwaysAdopt
}

internal enum AdoptionSpouseQuestionMode
{
    Vanilla,
    OverwriteAdoptionDialogue,
    Additional,
    AllowPregnancies
}


internal enum ImpossiblePairingPregnantTarget
{
    Farmer,
    Partner
}

internal enum PredefinedGSQ
{
    None,
    SpouseBirthday,
    FestivalActive,
    CurrentSeason,
    CurrentFestival,
    WeatherRain,
    Weather,
    Weekend,
    Weekday,
    HighHearts,
    GiftedToday,
    TalkedToday,
    Anniversary,
    SeenEventId,
    PlayerHasMailFlag,
    IsCommunityCenterComplete,
    IsJojaMartComplete,
    PlayerHasChildren,
    PlayerHasNoChildren,
    CustomGSQ,
    PlayerHasAchievement,
    MinHeartLevel,
    ExactHeartLevel
}

internal enum SeasonChoice
{
    Spring,
    Summer,
    Fall,
    Winter
}

internal enum WeatherChoice
{
    Sun,
    Rain,
    Storm,
    Snow,
    Wind,
    Festival,
    GreenRain
}

internal enum WeekdayChoice
{
    Sunday,
    Monday,
    Tuesday,
    Wednesday,
    Thursday,
    Friday,
    Saturday
}

internal enum CycleBaseChance
{
    None,
    VeryUnlikely,
    Low
}

internal enum FertileWindowSize
{
    Realistic,
    Longer,
    ExtraLong
}

internal enum FertileChanceLevel
{
    Realistic,
    Likely,
    VeryFertile
}

internal enum FestivalChoice
{
    EggFestival, // spring13
    FlowerDance, // spring24
    Luau, // summer11
    MoonlightJellies, // summer28
    StardewValleyFair, // fall16
    SpiritsEve, // fall27
    FestivalOfIce, // winter8
    FeastOfWinterStar, // winter25
    NightMarket, // Winter 15-17
    DesertFestival, // Spring 15-17
    TroutDerby, // Summer 20-21
    SquidFest // Winter 12-13
}

internal enum AchievementChoice
{
    Greenhorn = 0,
    Cowpoke = 1,
    Homesteader = 2,
    Millionaire = 3,
    Legend = 4,
    ACompleteCollection = 5,
    ANewFriend = 6,
    BestFriends = 7,
    TheBelovedFarmer = 9,
    Cliques = 11,
    Networking = 12,
    Popular = 13,
    Cook = 15,
    SousChef = 16,
    GourmetChef = 17,
    MovingUp = 18,
    LivingLarge = 19,
    DIY = 20,
    Artisan = 21,
    CraftMaster = 22,
    Fisherman = 24,
    OlMariner = 25,
    MasterAngler = 26,
    MotherCatch = 27,
    TreasureTrove = 28,
    Gofer = 29,
    ABigHelp = 30,
    Polyculture = 31,
    Monoculture = 32,
    FullShipment = 34,
    ADistantShore = 40,
    WellRead = 35,
    TwoThumbsUp = 36,
    BlueRibbon = 37,
    AnUnforgettableSoup = 38,
    GoodNeighbors = 39,
    DangerInTheDeep = 41,
    InfinitePower = 42,
    Perfection = 44
}

internal sealed class QuestionSlot
{
    public bool Enabled { get; set; }
    public string Text { get; set; } = "";
    public PredefinedGSQ Condition { get; set; } = PredefinedGSQ.None;
    public SeasonChoice Season { get; set; } = SeasonChoice.Spring;
    public FestivalChoice Festival { get; set; } = FestivalChoice.EggFestival;
    public WeatherChoice Weather { get; set; } = WeatherChoice.Sun;
    public WeekdayChoice Weekday { get; set; } = WeekdayChoice.Sunday;
    public string EventId { get; set; } = "";
    public string MailFlag { get; set; } = "";
    public string CustomGSQ { get; set; } = "";
    public AchievementChoice Achievement { get; set; } = AchievementChoice.Greenhorn;
    public int MinHeartLevel { get; set; } = 10;
    public int ExactHeartLevel { get; set; } = 10;
}

internal sealed class QuestionHistoryEntry
{
    public int DayAsked { get; set; }
    public long FarmerId { get; set; }
    public string? PartnerName { get; set; }
    public bool IsPlayerPlayer { get; set; }
    public bool HadPregnancyChance { get; set; }
    public int? PregnancyChancePercent { get; set; }
    public bool WasSuccessful { get; set; }
    public bool AnsweredYes { get; set; }
}

internal sealed class ScheduledQuestion
{
    public long FarmerId { get; set; }
    public string? PartnerName { get; set; }
    public bool IsPlayerPlayer { get; set; }
}

internal sealed class FarmerPregnancyState
{
    public int? IncrementalCurrentPercent { get; set; }
    public int? CycleOvulationDay { get; set; }
    public string? CycleSeason { get; set; }
    public int? CycleFertileDaysBefore { get; set; }
    public int? CycleFertileDaysAfter { get; set; }
    public int? CycleFertileChancePercent { get; set; }
    public int? LastAskedTotalDays { get; set; }
    public int? LastCycleFertileAskYear { get; set; }
    public string? SelectedSpouseName { get; set; }
    public int? SelectedSpouseDay { get; set; }
    public bool IsTryingForBaby { get; set; }
    public string? TryingStartedSeason { get; set; }
    public int? TryingStartedYear { get; set; }
    public int? LastConfirmAskSeason { get; set; }
    public int? LastConfirmAskYear { get; set; }
    public bool WasPregnantYesterday { get; set; }
    public int? ChildCountBeforePregnancy { get; set; }
    public bool ShouldAskAdoptionQuestion { get; set; }
}


internal sealed class NpcCycleState
{
    public int? CycleOvulationDay { get; set; }
    public string? CycleSeason { get; set; }
    public int? CycleFertileDaysBefore { get; set; }
    public int? CycleFertileDaysAfter { get; set; }
    public int? CycleFertileChancePercent { get; set; }
    public int? LastCycleFertileAskYear { get; set; }
}


internal sealed class MultiplayerHostSettings
{
    public bool EnableMod { get; set; } = true;
    public bool EnablePregnancyOddsForPlayerNPC { get; set; } = true;
    public bool EnablePregnancyOddsForPlayerPlayer { get; set; } = true;
    public bool BoostChanceOnSpecialDays { get; set; } = true;
    public PregnancyMode Mode { get; set; } = PregnancyMode.NormalRng;
    public int NormalRngPercent { get; set; } = 20;
    public int IncrementalStartPercent { get; set; } = 5;
    public int IncrementalStepPercent { get; set; } = 5;
    public int IncrementalMaxPercent { get; set; } = 90;
    public FertileWindowSize CycleFertileWindow { get; set; } = FertileWindowSize.Realistic;
    public FertileChanceLevel CycleFertileChance { get; set; } = FertileChanceLevel.Realistic;
    public CycleBaseChance CycleBaseChance { get; set; } = CycleBaseChance.VeryUnlikely;
    public TryingMode TryingForBabyMode { get; set; } = TryingMode.AskAtNight;
    public int ConfirmStillTryingEverySeasons { get; set; } = 2;
}


internal sealed class MultiplayerFarmerOverrides
{
    public bool? PregnanciesWithFarmerPossible { get; set; }
    public bool? FarmerCanReceiveQuestions { get; set; }
    public PregnancyChoiceMode? PregnancyChoiceSetting { get; set; }
    public bool? EnableQuestionsForRoommates { get; set; }
    public bool? AllowRoommatePregnancies { get; set; }
    public AdoptionSpouseQuestionMode? AdoptionSpouseQuestionMode { get; set; }
    public ImpossiblePairingPregnantTarget? ImpossiblePairingTarget { get; set; }
}


internal sealed class MultiplayerFarmerSettings
{
    public bool FarmerCanReceiveQuestions { get; set; } = true;
    public bool AllowSurpriseQuestions { get; set; } = false;
    public bool EnableQuestionsForRoommates { get; set; } = false;
    public bool AllowRoommatePregnancies { get; set; } = false;
    public PregnancyChoiceMode PregnancyChoiceSetting { get; set; } = PregnancyChoiceMode.VanillaBehavior;
    public bool? O_EnableQuestionsForRoommates { get; set; } = null;
    public bool? O_AllowRoommatePregnancies { get; set; } = null;
    public int? O_MinHeartsToAskForBaby { get; set; } = null;
    public PregnancyChoiceMode? O_PregnancyChoiceSetting { get; set; } = null;
    public AdoptionSpouseQuestionMode AdoptionSpouseQuestionMode { get; set; } = AdoptionSpouseQuestionMode.Vanilla;
    public int MinHeartsToAskForBaby { get; set; } = 14;
    public int AskChanceAtMinHeartsPercent { get; set; } = 5;
    public int AskChanceAtMaxHeartsPercent { get; set; } = 15;
    public int AskChanceDailyJitterPercent { get; set; } = 10;
    public int AskChanceDailyJitterPercentPlayerPlayer { get; set; } = 10;
    public ImpossiblePairingPregnantTarget ImpossiblePairingTarget { get; set; } = ImpossiblePairingPregnantTarget.Partner;
    public bool AllowQuestionAtMaxChildren { get; set; } = false;
    public string StillTryingQuestionNPC { get; set; } = "Do you still want us to try for a baby?";
    public string StillTryingQuestionPlayer { get; set; } = "Do you still want us to try for a baby?";
    public SimpleQuestionMode QuestionModePlayerNPC { get; set; } = SimpleQuestionMode.Vanilla;
    public SimpleQuestionMode QuestionModePlayerPlayer { get; set; } = SimpleQuestionMode.Vanilla;
    public List<QuestionSlot> NpcQuestions { get; set; } = new();
    public List<QuestionSlot> PlayerQuestions { get; set; } = new();
    public bool DebugMode { get; set; } = false;
}


internal sealed class MultiplayerGlobalState
{
    public List<QuestionHistoryEntry> QuestionHistory { get; set; } = [];
    public List<ScheduledQuestion> ScheduledQuestionsTonight { get; set; } = [];

    internal void ClearScheduledQuestions()
    {
        ScheduledQuestionsTonight.Clear();
    }
}
