using System.Collections.Generic;

namespace PregnancyOddsExpanded.Infrastructure;

internal sealed class ModConfig
{
    public bool EnableMod { get; set; } = true;
    public bool EnablePregnancyOddsForPlayerNPC { get; set; } = true;
    public bool EnablePregnancyOddsForPlayerPlayer { get; set; } = true;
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
    public ImpossiblePairingPregnantTarget ImpossiblePairingTarget { get; set; } = ImpossiblePairingPregnantTarget.Partner;
    public bool BoostChanceOnSpecialDays { get; set; } = true;
    public PregnancyMode Mode { get; set; } = PregnancyMode.NormalRng;
    public int NormalRngPercent { get; set; } = 20;
    public int MinHeartsToAskForBaby { get; set; } = 14;
    public int IncrementalStartPercent { get; set; } = 5;
    public int IncrementalStepPercent { get; set; } = 5;
    public int IncrementalMaxPercent { get; set; } = 90;
    public FertileWindowSize CycleFertileWindow { get; set; } = FertileWindowSize.Realistic;
    public FertileChanceLevel CycleFertileChance { get; set; } = FertileChanceLevel.Realistic;
    public CycleBaseChance CycleBaseChance { get; set; } = CycleBaseChance.VeryUnlikely;
    public int AskChanceAtMinHeartsPercent { get; set; } = 5;
    public int AskChanceAtMaxHeartsPercent { get; set; } = 15;
    public int AskChanceDailyJitterPercent { get; set; } = 10;
    public int AskChanceDailyJitterPercentPlayerPlayer { get; set; } = 10;
    public bool AllowQuestionAtMaxChildren { get; set; } = false;
    public TryingMode TryingForBabyMode { get; set; } = TryingMode.AskAtNight;
    public int ConfirmStillTryingEverySeasons { get; set; } = 2;
    public string StillTryingQuestionNPC { get; set; } = "Do you still want us to try for a baby?";
    public string StillTryingQuestionPlayer { get; set; } = "Do you still want us to try for a baby?";
    public SimpleQuestionMode QuestionModePlayerNPC { get; set; } = SimpleQuestionMode.Vanilla;
    public SimpleQuestionMode QuestionModePlayerPlayer { get; set; } = SimpleQuestionMode.Vanilla;

    public List<QuestionSlot> NpcQuestions { get; set; } = new List<QuestionSlot>
    {
        new() { Text = "Should we try for a baby, {0}?" },
        new()
        {
            Text =
                "I can't believe we are celebrating our anniversary already! Do you think we are ready to start a family?",
            Condition = PredefinedGSQ.Anniversary
        },
        new(), new(), new(), new(), new(), new(),
        new(), new(), new(), new(), new(), new(), new(), new()
    };

    public List<QuestionSlot> PlayerQuestions { get; set; } = new List<QuestionSlot>
    {
        new(), new(), new(), new(), new(), new(), new(), new(),
        new(), new(), new(), new(), new(), new(), new(), new()
    };

    public bool DebugMode { get; set; } = false;
}