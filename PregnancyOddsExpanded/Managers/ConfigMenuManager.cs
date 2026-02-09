using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Locations;
using StardewValley.Menus;
using PregnancyOddsExpanded.Infrastructure;
using PregnancyOddsExpanded.Integration;

namespace PregnancyOddsExpanded
{
internal sealed class ConfigMenuManager : ModManagerBase
{
    private bool _pendingMenuReopen;
    private string? _pendingMenuReopenPage;
    private int _reopenTicksRemaining;
    private bool _needsGmcmRebuild;

    private ScrollStateManager? _scrollStateManager;
    private InteractiveTextBoxManager? _textBoxManager;

    internal ConfigMenuManager(ModEntry mod)
        : base(mod)
    {
    }

    internal void InitializeManagers()
    {
        _textBoxManager = new InteractiveTextBoxManager(Helper);
        _scrollStateManager = new ScrollStateManager(
            () => ModManifest,
            () => Integrations.GmcmApi,
            () => Config.DebugMode,
            this.LogDebuggingInfo
        );
    }

    internal void FlagGmcmRebuild()
    {
        _needsGmcmRebuild = true;
    }

    private bool IsRoommateRomanceEnabledByAnyMod(ModConfig? config = null)
        => Mod.Pregnancy.IsRoommateRomanceEnabledByAnyMod(config);

    private bool GetEffectiveEnableQuestionsForRoommates(Farmer? farmer = null)
        => Mod.Pregnancy.GetEffectiveEnableQuestionsForRoommates(farmer);

    private bool GetEffectiveAllowRoommatePregnancies(Farmer? farmer = null)
        => Mod.Pregnancy.GetEffectiveAllowRoommatePregnancies(farmer);

    private PregnancyChoiceMode GetEffectivePregnancyChoiceSetting(Farmer? farmer = null)
        => Mod.Pregnancy.GetEffectivePregnancyChoiceSetting(farmer);

    private AdoptionSpouseQuestionMode GetEffectiveAdoptionSpouseQuestionMode(Farmer? farmer = null)
        => Mod.Pregnancy.GetEffectiveAdoptionSpouseQuestionMode(farmer);

    private ImpossiblePairingPregnantTarget GetEffectiveImpossiblePairingTarget(Farmer? farmer = null)
        => Mod.Pregnancy.GetEffectiveImpossiblePairingTarget(farmer);

    private int GetEffectiveMinHeartsFromMods(Farmer? farmer = null)
        => Mod.Pregnancy.GetEffectiveMinHeartsFromMods(farmer);

    private MultiplayerFarmerOverrides GetFarmerOverrides(Farmer? farmer)
        => Mod.Multiplayer.GetFarmerOverrides(farmer);

    private void WriteFarmerOverridesToModData(Farmer? farmer, MultiplayerFarmerOverrides overrides)
        => Mod.Multiplayer.WriteFarmerOverridesToModData(farmer, overrides);
    #region GMCM Registration
    internal void RegisterConfigMenu()
    {
        var gmcm = Integrations.GmcmApi!;

        if (_textBoxManager == null)
            _textBoxManager = new InteractiveTextBoxManager(Helper);

        try
        {
            gmcm.Unregister(this.ModManifest);
        }
        catch (Exception ex)
            {
                this.LogDebuggingInfo($"Unregister failed: {ex.Message}");
            }

            string FormatConditionName(string s) => TR.Get($"gmcm.Condition.{s}", new { @default = s });
            string FormatFestivalName(string s) => TR.Get($"gmcm.Festival.{s}", new { @default = s });
            string FormatWeatherName(string s) => TR.Get($"gmcm.Weather.{s}", new { @default = s });
            string FormatWeekdayName(string s) => TR.Get($"gmcm.Weekday.{s}", new { @default = s });

            string FormatAchievementName(string s) =>
                TR.Get($"gmcm.Achievement.{s}", new { @default = s });

            _textBoxManager?.DeselectAll();
            _textBoxManager?.SaveAll();
            _textBoxManager?.ClearAll();

            void AddWideTextOption(string labelKey, string? tooltipKey, Func<string> getValue, Action<string> setValue,
                string? fieldId = null, int customHeight = 144)
            {
                string actualFieldId = fieldId ?? $"widetext_{labelKey}";
                int GetWidth() => Math.Min(1200, Game1.uiViewport.Width - 200) / 2;
                Func<string>? tooltip = tooltipKey == null
                    ? null
                    : () => TR.Get(tooltipKey);

                _textBoxManager?.RegisterTextBox(actualFieldId, getValue, setValue, GetWidth(), customHeight);
                _textBoxManager?.SyncValue(actualFieldId);

                gmcm.AddComplexOption(
                    mod: this.ModManifest,
                    name: () => TR.Get(labelKey),
                    tooltip: tooltip!,
                    draw: (batch, position) =>
                        _textBoxManager?.Draw(actualFieldId, batch, position),
                    beforeMenuOpened: () => _textBoxManager?.SyncValue(actualFieldId),
                    beforeSave: () => _textBoxManager?.SaveValue(actualFieldId),
                    beforeReset: () => _textBoxManager?.ResetValue(actualFieldId),
                    height: () => customHeight,
                    fieldId: actualFieldId
                );
            }

            bool ConditionNeedsConfig(PredefinedGSQ condition) =>
                condition is PredefinedGSQ.CurrentSeason or PredefinedGSQ.CurrentFestival or PredefinedGSQ.Weather
                    or PredefinedGSQ.Weekday or PredefinedGSQ.SeenEventId or PredefinedGSQ.PlayerHasMailFlag
                    or PredefinedGSQ.CustomGSQ or PredefinedGSQ.PlayerHasAchievement or PredefinedGSQ.MinHeartLevel
                    or PredefinedGSQ.ExactHeartLevel;

            string GetConditionConfigSummary(PredefinedGSQ condition) => condition switch
            {
                PredefinedGSQ.CurrentSeason => TR.Get("gmcm.ConditionConfig.Season.summary"),
                PredefinedGSQ.CurrentFestival => TR.Get("gmcm.ConditionConfig.Festival.summary"),
                PredefinedGSQ.Weather => TR.Get("gmcm.ConditionConfig.Weather.summary"),
                PredefinedGSQ.Weekday => TR.Get("gmcm.ConditionConfig.Weekday.summary"),
                PredefinedGSQ.SeenEventId => TR.Get("gmcm.ConditionConfig.EventId.summary"),
                PredefinedGSQ.PlayerHasMailFlag => TR.Get("gmcm.ConditionConfig.MailFlag.summary"),
                PredefinedGSQ.CustomGSQ => TR.Get("gmcm.ConditionConfig.CustomGSQ.summary"),
                PredefinedGSQ.PlayerHasAchievement =>
                    TR.Get("gmcm.ConditionConfig.Achievement.summary"),
                PredefinedGSQ.MinHeartLevel => TR.Get("gmcm.ConditionConfig.MinHeart.summary"),
                PredefinedGSQ.ExactHeartLevel => TR.Get("gmcm.ConditionConfig.ExactHeart.summary"),
                _ => ""
            };

            void RegisterNPCQuestion(
                int questionNumber,
                Func<PredefinedGSQ> getCondition,
                Action<PredefinedGSQ> setCondition,
                Func<bool> getEnabled, Action<bool> setEnabled,
                Func<string> getText, Action<string> setText)
            {
                gmcm.AddSectionTitle(this.ModManifest,
                    () => TR.Get($"gmcm.Question.NPC.{questionNumber}.title"));

                gmcm.AddBoolOption(this.ModManifest,
                    getValue: getEnabled,
                    setValue: setEnabled,
                    name: () => TR.Get("gmcm.Question.Enabled.title"),
                    tooltip: () => TR.Get("gmcm.Question.Enabled.tooltip"));

                AddWideTextOption($"gmcm.Question.NPC.{questionNumber}.Text", "gmcm.Question.Text.tooltip",
                    getText, v => setText(v ?? ""));

                string conditionFieldId = $"npc_q{questionNumber}_condition";


                gmcm.AddTextOption(this.ModManifest,
                    getValue: () => getCondition().ToString(),
                    setValue: v =>
                    {
                        if (Enum.TryParse<PredefinedGSQ>(v, out var c) && getCondition() != c)
                        {
                            _scrollStateManager?.SaveScrollPosition("questions_npc");
                            _textBoxManager?.SaveAll();

                            setCondition(c);
                            Helper.WriteConfig(Config);

                            _pendingMenuReopenPage = "questions_npc";
                            _pendingMenuReopen = true;
                            _reopenTicksRemaining = 10;
                        }
                    },
                    name: () => TR.Get("gmcm.Condition.name"),
                    tooltip: () => TR.Get("gmcm.Condition.tooltip"),
                    allowedValues: Enum.GetNames(typeof(PredefinedGSQ)),
                    formatAllowedValue: FormatConditionName,
                    fieldId: conditionFieldId);


                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.configcond.description"));

                string pageId = $"npc_q{questionNumber}_config";
                gmcm.AddPageLink(this.ModManifest, pageId,
                    () => TR.Get("gmcm.ConditionConfig.PageLink.text"),
                    () => GetConditionConfigSummary(getCondition()));


                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.spacer.description"));
            }

            void RegisterNPCQuestionConditionPage(
                int questionNumber,
                Func<PredefinedGSQ> getCondition,
                Func<SeasonChoice> getSeason, Action<SeasonChoice> setSeason,
                Func<FestivalChoice> getFestival, Action<FestivalChoice> setFestival,
                Func<WeatherChoice> getWeather, Action<WeatherChoice> setWeather,
                Func<WeekdayChoice> getWeekday, Action<WeekdayChoice> setWeekday,
                Func<string> getEventId, Action<string> setEventId,
                Func<string> getMailFlag, Action<string> setMailFlag,
                Func<string> getCustomGSQ, Action<string> setCustomGSQ,
                Func<AchievementChoice> getAchievement, Action<AchievementChoice> setAchievement,
                Func<int> getMinHeart, Action<int> setMinHeart,
                Func<int> getExactHeart, Action<int> setExactHeart)
            {
                string pageId = $"npc_q{questionNumber}_config";
                var currentCondition = getCondition();

                gmcm.AddPage(this.ModManifest, pageId,
                    () => TR.Get("gmcm.ConditionConfig.NPC.Page.title",
                        new { num = questionNumber, condition = FormatConditionName(currentCondition.ToString()) }));

                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.ConditionConfig.Page.description",
                        new { condition = FormatConditionName(currentCondition.ToString()) }));

                string summary = GetConditionConfigSummary(currentCondition);
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    gmcm.AddParagraph(this.ModManifest, () => summary);
                }

                if (currentCondition == PredefinedGSQ.CurrentSeason)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getSeason().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<SeasonChoice>(v, out var s))
                            {
                                setSeason(s);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Season.name"),
                        tooltip: () => TR.Get("gmcm.Season.tooltip"),
                        allowedValues: Enum.GetNames(typeof(SeasonChoice)),
                        formatAllowedValue: s => s,
                        fieldId: $"npc_q{questionNumber}_season");
                }

                if (currentCondition == PredefinedGSQ.CurrentFestival)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getFestival().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<FestivalChoice>(v, out var f))
                            {
                                setFestival(f);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Festival.name"),
                        tooltip: () => TR.Get("gmcm.Festival.tooltip"),
                        allowedValues: Enum.GetNames(typeof(FestivalChoice)),
                        formatAllowedValue: FormatFestivalName,
                        fieldId: $"npc_q{questionNumber}_festival");
                }

                if (currentCondition == PredefinedGSQ.Weather)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getWeather().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<WeatherChoice>(v, out var w))
                            {
                                setWeather(w);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Weather.name"),
                        tooltip: () => TR.Get("gmcm.Weather.tooltip"),
                        allowedValues: Enum.GetNames(typeof(WeatherChoice)),
                        formatAllowedValue: FormatWeatherName,
                        fieldId: $"npc_q{questionNumber}_weather");
                }

                if (currentCondition == PredefinedGSQ.Weekday)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getWeekday().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<WeekdayChoice>(v, out var wd))
                            {
                                setWeekday(wd);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Weekday.name"),
                        tooltip: () => TR.Get("gmcm.Weekday.tooltip"),
                        allowedValues: Enum.GetNames(typeof(WeekdayChoice)),
                        formatAllowedValue: FormatWeekdayName,
                        fieldId: $"npc_q{questionNumber}_weekday");
                }

                if (currentCondition == PredefinedGSQ.SeenEventId)
                {
                    AddWideTextOption("gmcm.EventID.name", "gmcm.EventID.tooltip",
                        getValue: () => getEventId() ?? "",
                        setValue: v =>
                        {
                            setEventId(v ?? "");
                            Helper.WriteConfig(Config);
                        },
                        fieldId: $"npc_q{questionNumber}_eventId",
                        customHeight: 98);
                }

                if (currentCondition == PredefinedGSQ.PlayerHasMailFlag)
                {
                    AddWideTextOption("gmcm.MailFlag.name", "gmcm.MailFlag.tooltip",
                        getValue: () => getMailFlag() ?? "",
                        setValue: v =>
                        {
                            setMailFlag(v ?? "");
                            Helper.WriteConfig(Config);
                        },
                        fieldId: $"npc_q{questionNumber}_mailFlag",
                        customHeight: 98);
                }

                if (currentCondition == PredefinedGSQ.CustomGSQ)
                {
                    AddWideTextOption($"gmcm.CustomGSQ.name", "gmcm.CustomGSQ.NPC.tooltip",
                        getValue: () => getCustomGSQ() ?? "",
                        setValue: v =>
                        {
                            setCustomGSQ(v ?? "");
                            Helper.WriteConfig(Config);
                        },
                        fieldId: $"npc_q{questionNumber}_customGSQ",
                        customHeight: 98);
                }

                if (currentCondition == PredefinedGSQ.PlayerHasAchievement)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getAchievement().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<AchievementChoice>(v, out var a))
                            {
                                setAchievement(a);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Achievement.name"),
                        tooltip: () => TR.Get("gmcm.Achievement.tooltip"),
                        allowedValues: Enum.GetNames(typeof(AchievementChoice)),
                        formatAllowedValue: FormatAchievementName,
                        fieldId: $"npc_q{questionNumber}_achievement");
                }

                if (currentCondition == PredefinedGSQ.MinHeartLevel)
                {
                    gmcm.AddNumberOption(this.ModManifest,
                        getValue: () => getMinHeart(),
                        setValue: v =>
                        {
                            setMinHeart(Math.Clamp((int)Math.Round(v), 1, 14));
                            Helper.WriteConfig(Config);
                        },
                        name: () => TR.Get("gmcm.MinHeartLevel.name"),
                        tooltip: () => TR.Get("gmcm.MinHeartLevel.tooltip"),
                        min: 1, max: 14, interval: 1,
                        formatValue: v => $"{(int)Math.Round(v)} {TR.Get("gmcm.format.hearts")}",
                        fieldId: $"npc_q{questionNumber}_minHearts");
                }

                if (currentCondition == PredefinedGSQ.ExactHeartLevel)
                {
                    gmcm.AddNumberOption(this.ModManifest,
                        getValue: () => getExactHeart(),
                        setValue: v =>
                        {
                            setExactHeart(Math.Clamp((int)Math.Round(v), 1, 14));
                            Helper.WriteConfig(Config);
                        },
                        name: () => TR.Get("gmcm.ExactHeartLevel.name"),
                        tooltip: () => TR.Get("gmcm.ExactHeartLevel.tooltip"),
                        min: 1, max: 14, interval: 1,
                        formatValue: v => $"{(int)Math.Round(v)} {TR.Get("gmcm.format.hearts")}",
                        fieldId: $"npc_q{questionNumber}_exactHearts");
                }

                if (!ConditionNeedsConfig(currentCondition))
                {
                    gmcm.AddParagraph(this.ModManifest,
                        () => TR.Get("gmcm.ConditionConfig.NoExtraSettings"));
                }
            }

            void RegisterPlayerQuestion(
                int questionNumber,
                Func<PredefinedGSQ> getCondition,
                Action<PredefinedGSQ> setCondition,
                Func<bool> getEnabled, Action<bool> setEnabled,
                Func<string> getText, Action<string> setText)
            {
                gmcm.AddSectionTitle(this.ModManifest,
                    () => TR.Get($"gmcm.Question.Player.{questionNumber}.title"));

                gmcm.AddBoolOption(this.ModManifest,
                    getValue: getEnabled,
                    setValue: setEnabled,
                    name: () => TR.Get("gmcm.Question.Enabled.title"),
                    tooltip: () => TR.Get("gmcm.Question.Enabled.tooltip"));

                AddWideTextOption($"gmcm.Question.Player.{questionNumber}.Text", "gmcm.Question.Text.tooltip",
                    getText, v => setText(v ?? ""));

                string conditionFieldId = $"player_q{questionNumber}_condition";


                gmcm.AddTextOption(this.ModManifest,
                    getValue: () => getCondition().ToString(),
                    setValue: v =>
                    {
                        if (Enum.TryParse<PredefinedGSQ>(v, out var c) && getCondition() != c)
                        {
                            _scrollStateManager?.SaveScrollPosition("questions_player");
                            _textBoxManager?.SaveAll();

                            setCondition(c);
                            Helper.WriteConfig(Config);

                            _pendingMenuReopenPage = "questions_player";
                            _pendingMenuReopen = true;
                            _reopenTicksRemaining = 10;
                        }
                    },
                    name: () => TR.Get("gmcm.Condition.name"),
                    tooltip: () => TR.Get("gmcm.Condition.tooltip"),
                    allowedValues: Enum.GetNames(typeof(PredefinedGSQ)).Where(name =>
                        name != nameof(PredefinedGSQ.SpouseBirthday) &&
                        name != nameof(PredefinedGSQ.GiftedToday) &&
                        name != nameof(PredefinedGSQ.TalkedToday) &&
                        name != nameof(PredefinedGSQ.HighHearts) &&
                        name != nameof(PredefinedGSQ.MinHeartLevel) &&
                        name != nameof(PredefinedGSQ.ExactHeartLevel)
                    ).ToArray(),
                    formatAllowedValue: FormatConditionName,
                    fieldId: conditionFieldId);


                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.configcond.description"));

                string pageId = $"player_q{questionNumber}_config";
                gmcm.AddPageLink(this.ModManifest, pageId,
                    () => TR.Get("gmcm.ConditionConfig.PageLink.text"),
                    () => GetConditionConfigSummary(getCondition()));


                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.spacer.description"));
            }

            void RegisterPlayerQuestionConditionPage(
                int questionNumber,
                Func<PredefinedGSQ> getCondition,
                Func<SeasonChoice> getSeason, Action<SeasonChoice> setSeason,
                Func<FestivalChoice> getFestival, Action<FestivalChoice> setFestival,
                Func<WeatherChoice> getWeather, Action<WeatherChoice> setWeather,
                Func<WeekdayChoice> getWeekday, Action<WeekdayChoice> setWeekday,
                Func<string> getEventId, Action<string> setEventId,
                Func<string> getMailFlag, Action<string> setMailFlag,
                Func<string> getCustomGSQ, Action<string> setCustomGSQ,
                Func<AchievementChoice> getAchievement, Action<AchievementChoice> setAchievement)
            {
                string pageId = $"player_q{questionNumber}_config";
                var currentCondition = getCondition();

                gmcm.AddPage(this.ModManifest, pageId,
                    () => TR.Get("gmcm.ConditionConfig.Player.Page.title",
                        new { num = questionNumber, condition = FormatConditionName(currentCondition.ToString()) }));

                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.ConditionConfig.Page.description",
                        new { condition = FormatConditionName(currentCondition.ToString()) }));

                string summary = GetConditionConfigSummary(currentCondition);
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    gmcm.AddParagraph(this.ModManifest, () => summary);
                }

                if (currentCondition == PredefinedGSQ.CurrentSeason)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getSeason().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<SeasonChoice>(v, out var s))
                            {
                                setSeason(s);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Season.name"),
                        tooltip: () => TR.Get("gmcm.Season.tooltip"),
                        allowedValues: Enum.GetNames(typeof(SeasonChoice)),
                        formatAllowedValue: s => s,
                        fieldId: $"player_q{questionNumber}_season");
                }

                if (currentCondition == PredefinedGSQ.CurrentFestival)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getFestival().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<FestivalChoice>(v, out var f))
                            {
                                setFestival(f);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Festival.name"),
                        tooltip: () => TR.Get("gmcm.Festival.tooltip"),
                        allowedValues: Enum.GetNames(typeof(FestivalChoice)),
                        formatAllowedValue: FormatFestivalName,
                        fieldId: $"player_q{questionNumber}_festival");
                }

                if (currentCondition == PredefinedGSQ.Weather)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getWeather().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<WeatherChoice>(v, out var w))
                            {
                                setWeather(w);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Weather.name"),
                        tooltip: () => TR.Get("gmcm.Weather.tooltip"),
                        allowedValues: Enum.GetNames(typeof(WeatherChoice)),
                        formatAllowedValue: FormatWeatherName,
                        fieldId: $"player_q{questionNumber}_weather");
                }

                if (currentCondition == PredefinedGSQ.Weekday)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getWeekday().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<WeekdayChoice>(v, out var wd))
                            {
                                setWeekday(wd);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Weekday.name"),
                        tooltip: () => TR.Get("gmcm.Weekday.tooltip"),
                        allowedValues: Enum.GetNames(typeof(WeekdayChoice)),
                        formatAllowedValue: FormatWeekdayName,
                        fieldId: $"player_q{questionNumber}_weekday");
                }

                if (currentCondition == PredefinedGSQ.SeenEventId)
                {
                    AddWideTextOption("gmcm.EventID.name", "gmcm.EventID.tooltip",
                        getValue: () => getEventId() ?? "",
                        setValue: v =>
                        {
                            setEventId(v ?? "");
                            Helper.WriteConfig(Config);
                        },
                        fieldId: $"player_q{questionNumber}_eventId",
                        customHeight: 98);
                }

                if (currentCondition == PredefinedGSQ.PlayerHasMailFlag)
                {
                    AddWideTextOption("gmcm.MailFlag.name", "gmcm.MailFlag.tooltip",
                        getValue: () => getMailFlag() ?? "",
                        setValue: v =>
                        {
                            setMailFlag(v ?? "");
                            Helper.WriteConfig(Config);
                        },
                        fieldId: $"player_q{questionNumber}_mailFlag",
                        customHeight: 98);
                }

                if (currentCondition == PredefinedGSQ.CustomGSQ)
                {
                    AddWideTextOption($"gmcm.CustomGSQ.name", "gmcm.CustomGSQ.Player.tooltip",
                        getValue: () => getCustomGSQ() ?? "",
                        setValue: v =>
                        {
                            setCustomGSQ(v ?? "");
                            Helper.WriteConfig(Config);
                        },
                        fieldId: $"player_q{questionNumber}_customGSQ",
                        customHeight: 98);
                }

                if (currentCondition == PredefinedGSQ.PlayerHasAchievement)
                {
                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => getAchievement().ToString(),
                        setValue: v =>
                        {
                            if (Enum.TryParse<AchievementChoice>(v, out var a))
                            {
                                setAchievement(a);
                                Helper.WriteConfig(Config);
                            }
                        },
                        name: () => TR.Get("gmcm.Achievement.name"),
                        tooltip: () => TR.Get("gmcm.Achievement.tooltip"),
                        allowedValues: Enum.GetNames(typeof(AchievementChoice)),
                        formatAllowedValue: FormatAchievementName,
                        fieldId: $"player_q{questionNumber}_achievement");
                }

                if (!ConditionNeedsConfig(currentCondition))
                {
                    gmcm.AddParagraph(this.ModManifest,
                        () => TR.Get("gmcm.ConditionConfig.NoExtraSettings"));
                }
            }

            void AddIndentedParagraph(
                Func<string> text,
                Func<string>? tooltip = null,
                string? fieldId = null)
            {
                const float outerPadding = 8f;
                const float indent = 24f;

                gmcm.AddComplexOption(
                    mod: this.ModManifest,
                    name: () => "",
                    tooltip: tooltip!,
                    fieldId: fieldId!,
                    draw: (b, pos) =>
                    {
                        SpriteFont font = Game1.smallFont;

                        float tableWidth = Math.Min(1200f, Game1.uiViewport.Width - 200f);
                        float tableLeftX = pos.X - (tableWidth / 2f);

                        float leftX = tableLeftX + outerPadding + indent;
                        int wrapWidth = Math.Max(1, (int)(tableWidth - outerPadding * 2f - indent));

                        string wrapped = Game1.parseText(text() ?? "", font, wrapWidth);

                        float y = pos.Y;
                        foreach (string rawLine in wrapped.Split('\n'))
                        {
                            string line = rawLine.TrimEnd('\r');
                            b.DrawString(font, line, new Vector2(leftX, y), Game1.textColor);
                            y += font.LineSpacing;
                        }
                    },
                    height: () =>
                    {
                        SpriteFont font = Game1.smallFont;

                        float tableWidth = Math.Min(1200f, Game1.uiViewport.Width - 200f);
                        int wrapWidth = Math.Max(1, (int)(tableWidth - outerPadding * 2f - indent));

                        string wrapped = Game1.parseText(text() ?? "", font, wrapWidth);
                        int lineCount = Math.Max(1, wrapped.Split('\n').Length);

                        return lineCount * font.LineSpacing + 6;
                    }
                );
            }

            gmcm.Register(this.ModManifest,
                reset: () =>
                {
                    _scrollStateManager?.SaveScrollPosition(null);

                    ModEntry.Config = new ModConfig();
                    Mod.Pregnancy.EnsureQuestionSlots(ModEntry.Config);
                    Helper.WriteConfig(ModEntry.Config);
                    RegisterConfigMenu();

                    if (Context.IsWorldReady && Game1.player != null)
                    {
                        Mod.Multiplayer.OnMultiplayerConfigChanged();
                    }

                    _scrollStateManager?.ClearAll();
                },
                save: () =>
                {
                    string? currentPage = null;
                    if (Integrations.GmcmApi?.TryGetCurrentMenu(out var mod, out currentPage) == true &&
                        mod.UniqueID == ModId)
                    {
                        _scrollStateManager?.SaveScrollPosition(currentPage);
                    }

                    _textBoxManager?.SaveAll();
                    Helper.WriteConfig(Config);

                    if (Context.IsWorldReady && Game1.player != null)
                    {
                        Mod.Multiplayer.OnMultiplayerConfigChanged();
                    }

                    _scrollStateManager?.ScheduleRestoreFromSaved(currentPage);
                });

            gmcm.OnFieldChanged(ModManifest, Mod.Multiplayer.OnGmcmFieldChanged);

            const string infoPageId = "pregnancyOddsExpandedInfo";


            #region Main Page
            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.overview.description"));

            gmcm.AddPageLink(this.ModManifest,
                infoPageId,
                () => TR.Get("gmcm.Info.link"),
                () => TR.Get("gmcm.Info.link.tooltip"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.PregnancyOdds.settingstitle")
            );

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.Mode.Paragraph.description"));

            gmcm.AddBoolOption(this.ModManifest,
                getValue: () => Config.EnablePregnancyOddsForPlayerNPC,
                setValue: v => Config.EnablePregnancyOddsForPlayerNPC = v,
                name: () => TR.Get("gmcm.EnablePregnancyOddsForPlayerNPC.title"),
                tooltip: () => TR.Get("gmcm.EnablePregnancyOddsForPlayerNPC.tooltip"));

            gmcm.AddBoolOption(this.ModManifest,
                getValue: () => Config.EnablePregnancyOddsForPlayerPlayer,
                setValue: v => Config.EnablePregnancyOddsForPlayerPlayer = v,
                name: () => TR.Get("gmcm.EnablePregnancyOddsForPlayerPlayer.title"),
                tooltip: () => TR.Get("gmcm.EnablePregnancyOddsForPlayerPlayer.tooltip"));

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.Mode.ToString(),
                setValue: v =>
                {
                    if (Enum.TryParse<PregnancyMode>(v, out var m) && Config.Mode != m)
                    {
                        _scrollStateManager?.SaveScrollPosition(null);
                        _textBoxManager?.SaveAll();

                        Config.Mode = m;
                        Helper.WriteConfig(Config);

                        _pendingMenuReopenPage = null;
                        _pendingMenuReopen = true;
                        _reopenTicksRemaining = 10;
                    }
                },
                name: () => TR.Get("gmcm.Mode.title"),
                tooltip: () => TR.Get("gmcm.Mode.tooltip"),
                allowedValues: new[]
                {
                    nameof(PregnancyMode.NormalRng),
                    nameof(PregnancyMode.Incremental),
                    nameof(PregnancyMode.Cycle)
                },
                formatAllowedValue: val => TR.Get($"gmcm.Mode.{val}"),
                fieldId: "whichpregnancyMode");

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.Mode.SaveThenConfig.description"));

            string GetModeConfigSummary(PregnancyMode mode) => mode switch
            {
                PregnancyMode.NormalRng => TR.Get("gmcm.ModeConfig.NormalRng.summary"),
                PregnancyMode.Incremental => TR.Get("gmcm.ModeConfig.Incremental.summary"),
                PregnancyMode.Cycle => TR.Get("gmcm.ModeConfig.Cycle.summary"),
                _ => ""
            };

            gmcm.AddPageLink(this.ModManifest, "pregmodeconf",
                () => TR.Get("gmcm.ModeConfig.PageLink.text"),
                () => GetModeConfigSummary(Config.Mode));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.AskFrequency.title")
            );

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.AskFrequency.Paragraph.description"));

            gmcm.AddNumberOption(this.ModManifest,
                getValue: () => Config.AskChanceAtMinHeartsPercent,
                setValue: v =>
                {
                    Config.AskChanceAtMinHeartsPercent = Math.Clamp((int)Math.Round(v), 0, 100);
                },
                name: () => TR.Get("gmcm.AskChanceAtMinHeartsPercent.title"),
                tooltip: () => TR.Get("gmcm.AskChanceAtMinHeartsPercent.tooltip"),
                min: 0, max: 100, interval: 1,
                formatValue: v => $"{(int)Math.Round(v)}%");

            gmcm.AddNumberOption(this.ModManifest,
                getValue: () => Config.AskChanceAtMaxHeartsPercent,
                setValue: v =>
                {
                    Config.AskChanceAtMaxHeartsPercent = Math.Clamp((int)Math.Round(v), 0, 100);
                },
                name: () => TR.Get("gmcm.AskChanceAtMaxHeartsPercent.title"),
                tooltip: () => TR.Get("gmcm.AskChanceAtMaxHeartsPercent.tooltip"),
                min: 0, max: 100, interval: 1,
                formatValue: v => $"{(int)Math.Round(v)}%");
            gmcm.AddNumberOption(this.ModManifest,
                getValue: () => Config.O_MinHeartsToAskForBaby ?? -1,
                setValue: v =>
                {
                    int val = (int)Math.Round(v);
                    Config.O_MinHeartsToAskForBaby = val < 0 ? null : Math.Clamp(val, 0, 14);
                },
                name: () => TR.Get("gmcm.MinHeartsToAskForBaby.title",
                    new { count = GetEffectiveMinHeartsFromMods() }),
                tooltip: () => TR.Get("gmcm.MinHeartsToAskForBaby.tooltip") +
                    (Mod.Pregnancy.HasPlannedParenthood ? $" ({TR.Get("gmcm.override.autodetected")})" : ""),
                min: -1, max: 14, interval: 1,
                formatValue: v => (int)Math.Round(v) < 0
                    ? TR.Get("gmcm.override.default", new { current = GetEffectiveMinHeartsFromMods() })
                    : $"{(int)Math.Round(v)} {TR.Get("gmcm.format.hearts")}");

            gmcm.AddBoolOption(this.ModManifest,
                getValue: () => Config.BoostChanceOnSpecialDays,
                setValue: v =>
                {
                    Config.BoostChanceOnSpecialDays = v;
                },
                name: () => TR.Get("gmcm.BoostChanceOnSpecialDays.title"),
                tooltip: () => TR.Get("gmcm.BoostChanceOnSpecialDays.tooltip"));

            gmcm.AddBoolOption(this.ModManifest,
                getValue: () => Config.AllowSurpriseQuestions,
                setValue: v =>
                {
                    Config.AllowSurpriseQuestions = v;
                },
                name: () => TR.Get("gmcm.AllowSurpriseQuestions.title"),
                tooltip: () => TR.Get("gmcm.AllowSurpriseQuestions.tooltip"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));


            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.TryingForBabiesMode.title"),
                () => TR.Get("gmcm.TryingForBabiesMode.tooltip")
            );

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.TryingForBabiesMode.Paragraph.description"));

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.TryingForBabyMode.ToString(),
                setValue: v =>
                {
                    if (Enum.TryParse<TryingMode>(v, out var m)) Config.TryingForBabyMode = m;
                },
                name: () => TR.Get("gmcm.TryingForBabyMode.title"),
                tooltip: () => TR.Get("gmcm.TryingForBabyMode.tooltip"),
                allowedValues: new[]
                {
                    nameof(TryingMode.AskAtNight),
                    nameof(TryingMode.AskOnceThenPassive)
                },
                formatAllowedValue: val => TR.Get($"gmcm.TryingForBabyMode.{val}"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.ConfirmStillTrying.Paragraph.description"));

            gmcm.AddNumberOption(this.ModManifest,
                getValue: () => Config.ConfirmStillTryingEverySeasons,
                setValue: v => Config.ConfirmStillTryingEverySeasons = Math.Max(0, (int)Math.Round(v)),
                name: () => TR.Get("gmcm.ConfirmStillTryingEverySeasons.title"),
                tooltip: () => TR.Get("gmcm.ConfirmStillTryingEverySeasons.tooltip"),
                min: 0, max: 8, interval: 1,
                formatValue: v => (int)Math.Round(v) == 0
                    ? TR.Get("gmcm.ConfirmStillTryingEverySeasons.never")
                    : TR.Get("gmcm.ConfirmStillTryingEverySeasons.format",
                        new { count = (int)Math.Round(v) }));

            AddWideTextOption("gmcm.StillTryingQuestionNPC.title", "gmcm.StillTryingQuestionNPC.tooltip",
                () => Config.StillTryingQuestionNPC, v => Config.StillTryingQuestionNPC = v ?? "");

            AddWideTextOption("gmcm.StillTryingQuestionPlayer.title", "gmcm.StillTryingQuestionPlayer.tooltip",
                () => Config.StillTryingQuestionPlayer, v => Config.StillTryingQuestionPlayer = v ?? "");

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.QuestionConfiguration.title"),
                () => TR.Get("gmcm.QuestionConfiguration.tooltip")
            );

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.QuestionModePlayerNPC.ToString(),
                setValue: v =>
                {
                    if (Enum.TryParse<SimpleQuestionMode>(v, out var m)) Config.QuestionModePlayerNPC = m;
                },
                name: () => TR.Get("gmcm.QuestionModePlayerNPC.title"),
                tooltip: () => TR.Get("gmcm.QuestionModePlayerNPC.tooltip"),
                allowedValues: new[]
                {
                    nameof(SimpleQuestionMode.Vanilla),
                    nameof(SimpleQuestionMode.Custom)
                },
                formatAllowedValue: val => TR.Get($"gmcm.QuestionMode.{val}"));

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.QuestionModePlayerPlayer.ToString(),
                setValue: v =>
                {
                    if (Enum.TryParse<SimpleQuestionMode>(v, out var m)) Config.QuestionModePlayerPlayer = m;
                },
                name: () => TR.Get("gmcm.QuestionModePlayerPlayer.title"),
                tooltip: () => TR.Get("gmcm.QuestionModePlayerPlayer.tooltip"),
                allowedValues: new[]
                {
                    nameof(SimpleQuestionMode.Vanilla),
                    nameof(SimpleQuestionMode.Custom)
                },
                formatAllowedValue: val => TR.Get($"gmcm.QuestionMode.{val}"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddPageLink(this.ModManifest, "questions_npc",
                () => TR.Get("gmcm.PageLink.QuestionsNPC.title"),
                () => TR.Get("gmcm.PageLink.QuestionsNPC.tooltip"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddPageLink(this.ModManifest, "questions_player",
                () => TR.Get("gmcm.PageLink.QuestionsPlayer.title"),
                () => TR.Get("gmcm.PageLink.QuestionsPlayer.tooltip"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddPageLink(this.ModManifest, "farmer_settings",
                () => TR.Get("gmcm.PageLink.FarmerSettings.title"),
                () => TR.Get("gmcm.PageLink.FarmerSettings.tooltip"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));
            #endregion

            #region Pregnancy Mode Page
            gmcm.AddPage(this.ModManifest, "pregmodeconf",
                () => Config.Mode switch
                {
                    PregnancyMode.NormalRng => TR.Get("gmcm.NormalRNG.title"),
                    PregnancyMode.Incremental => TR.Get("gmcm.IncrementalSettings.title"),
                    PregnancyMode.Cycle => TR.Get("gmcm.CycleSettings.title"),
                    _ => TR.Get("gmcm.ModeConfig.PageLink.text")
                });

            gmcm.AddParagraph(this.ModManifest,
                () => Config.Mode switch
                {
                    PregnancyMode.NormalRng => TR.Get("gmcm.NormalRNG.Paragraph.description"),
                    PregnancyMode.Incremental => TR.Get(
                        "gmcm.IncrementalSettings.Paragraph.description"),
                    PregnancyMode.Cycle => TR.Get("gmcm.CycleSettings.Paragraph.description"),
                    _ => ""
                });

            gmcm.AddParagraph(this.ModManifest, () => GetModeConfigSummary(Config.Mode));

            if (Config.Mode == PregnancyMode.NormalRng)
            {
                gmcm.AddNumberOption(this.ModManifest,
                    getValue: () => (float)Config.NormalRngPercent,
                    setValue: v =>
                    {
                        Config.NormalRngPercent = Math.Clamp((int)Math.Round(v), 0, 100);
                        Helper.WriteConfig(Config);
                    },
                    name: () => TR.Get("gmcm.NormalRngPercent.title"),
                    tooltip: () => TR.Get("gmcm.NormalRngPercent.tooltip",
                        new { percent = Config.NormalRngPercent }),
                    min: 0f, max: 100f, interval: 1f,
                    formatValue: v => $"{(int)Math.Round(v)}%");
            }

            if (Config.Mode == PregnancyMode.Incremental)
            {
                gmcm.AddNumberOption(this.ModManifest,
                    getValue: () => (float)Config.IncrementalStartPercent,
                    setValue: v =>
                    {
                        Config.IncrementalStartPercent = Math.Clamp((int)Math.Round(v), 0, 100);
                        Helper.WriteConfig(Config);
                    },
                    name: () => TR.Get("gmcm.IncrementalStartPercent.title"),
                    tooltip: () => TR.Get("gmcm.IncrementalStartPercent.tooltip"),
                    min: 0f, max: 100f, interval: 1f,
                    formatValue: v => $"{(int)Math.Round(v)}%");

                gmcm.AddNumberOption(this.ModManifest,
                    getValue: () => (float)Config.IncrementalStepPercent,
                    setValue: v =>
                    {
                        Config.IncrementalStepPercent = Math.Clamp((int)Math.Round(v), 0, 100);
                        Helper.WriteConfig(Config);
                    },
                    name: () => TR.Get("gmcm.IncrementalStepPercent.title"),
                    tooltip: () => TR.Get("gmcm.IncrementalStepPercent.tooltip"),
                    min: 0f, max: 100f, interval: 1f,
                    formatValue: v => $"+{(int)Math.Round(v)}%");

                gmcm.AddNumberOption(this.ModManifest,
                    getValue: () => (float)Config.IncrementalMaxPercent,
                    setValue: v =>
                    {
                        Config.IncrementalMaxPercent = Math.Clamp((int)Math.Round(v), 0, 100);
                        Helper.WriteConfig(Config);
                    },
                    name: () => TR.Get("gmcm.IncrementalMaxPercent.title"),
                    tooltip: () => TR.Get("gmcm.IncrementalMaxPercent.tooltip"),
                    min: 0f, max: 100f, interval: 1f,
                    formatValue: v => $"{(int)Math.Round(v)}%");
            }

            if (Config.Mode == PregnancyMode.Cycle)
            {
                gmcm.AddTextOption(this.ModManifest,
                    getValue: () => Config.CycleFertileWindow.ToString(),
                    setValue: v =>
                    {
                        if (Enum.TryParse<FertileWindowSize>(v, out var w))
                        {
                            Config.CycleFertileWindow = w;
                            Helper.WriteConfig(Config);
                        }
                    },
                    name: () => TR.Get("gmcm.CycleFertileWindow.title"),
                    tooltip: () => TR.Get("gmcm.CycleFertileWindow.tooltip"),
                    allowedValues: new[]
                    {
                        nameof(FertileWindowSize.Realistic), nameof(FertileWindowSize.Longer),
                        nameof(FertileWindowSize.ExtraLong)
                    },
                    formatAllowedValue: val => TR.Get($"gmcm.CycleFertileWindow.{val}"));

                gmcm.AddTextOption(this.ModManifest,
                    getValue: () => Config.CycleFertileChance.ToString(),
                    setValue: v =>
                    {
                        if (Enum.TryParse<FertileChanceLevel>(v, out var c))
                        {
                            Config.CycleFertileChance = c;
                            Helper.WriteConfig(Config);
                        }
                    },
                    name: () => TR.Get("gmcm.CycleFertileChance.title"),
                    tooltip: () => TR.Get("gmcm.CycleFertileChance.tooltip"),
                    allowedValues: new[]
                    {
                        nameof(FertileChanceLevel.Realistic), nameof(FertileChanceLevel.Likely),
                        nameof(FertileChanceLevel.VeryFertile)
                    },
                    formatAllowedValue: val => TR.Get($"gmcm.CycleFertileChance.{val}"));

                gmcm.AddTextOption(this.ModManifest,
                    getValue: () => Config.CycleBaseChance.ToString(),
                    setValue: v =>
                    {
                        if (Enum.TryParse<CycleBaseChance>(v, out var c))
                        {
                            Config.CycleBaseChance = c;
                            Helper.WriteConfig(Config);
                        }
                    },
                    name: () => TR.Get("gmcm.CycleBaseChance.title"),
                    tooltip: () => TR.Get("gmcm.CycleBaseChance.tooltip"),
                    allowedValues: new[]
                    {
                        nameof(CycleBaseChance.None), nameof(CycleBaseChance.VeryUnlikely), nameof(CycleBaseChance.Low)
                    },
                    formatAllowedValue: val => TR.Get($"gmcm.CycleBaseChance.{val}"));
            }
            #endregion

            #region Individual Farmer Settings
            gmcm.AddPage(this.ModManifest, "farmer_settings",
                () => TR.Get("gmcm.Page.FarmerSettings.title"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.Page.FarmerSettings.description"));

            if (!Context.IsWorldReady || Game1.player == null)
            {
                gmcm.AddParagraph(this.ModManifest,
                    () => TR.Get("gmcm.Page.FarmerSettings.unavailable"));
            }
            else
            {
                var allFarmers = Game1.getAllFarmers().Where(f => f != null).ToList();
                if (!Context.IsMainPlayer)
                    allFarmers = allFarmers
                        .Where(f => f.UniqueMultiplayerID == Game1.player.UniqueMultiplayerID)
                        .ToList();

                foreach (var farmer in allFarmers)
                {
                    string farmerName = farmer.Name;
                    bool showPlayerPlayerOverrides = Mod.Pregnancy.HasFreeLove || Mod.Pregnancy.HasPolyamorySweetLove || !Context.IsMultiplayer;
                    MultiplayerFarmerOverrides GetOverrides() => GetFarmerOverrides(farmer);
                    MultiplayerFarmerOverrides CloneOverrides(MultiplayerFarmerOverrides current) => new()
                    {
                        PregnanciesWithFarmerPossible = current.PregnanciesWithFarmerPossible,
                        FarmerCanReceiveQuestions = current.FarmerCanReceiveQuestions,
                        PregnancyChoiceSetting = current.PregnancyChoiceSetting,
                        EnableQuestionsForRoommates = current.EnableQuestionsForRoommates,
                        AllowRoommatePregnancies = current.AllowRoommatePregnancies,
                        AdoptionSpouseQuestionMode = current.AdoptionSpouseQuestionMode,
                        ImpossiblePairingTarget = current.ImpossiblePairingTarget
                    };

                    gmcm.AddSectionTitle(this.ModManifest,
                        () => farmerName);

                    if (showPlayerPlayerOverrides)
                    {
                        gmcm.AddTextOption(this.ModManifest,
                            getValue: () => GetOverrides().PregnanciesWithFarmerPossible switch
                            {
                                null => "Default",
                                true => "Yes",
                                false => "No"
                            },
                            setValue: v =>
                            {
                                var overrides = CloneOverrides(GetOverrides());
                                overrides.PregnanciesWithFarmerPossible = v switch
                                {
                                    "Yes" => true,
                                    "No" => false,
                                    _ => null
                                };
                                WriteFarmerOverridesToModData(farmer, overrides);
                            },
                            name: () => TR.Get("gmcm.FarmerPregnanciesWithFarmerPossible.title"),
                            tooltip: () => TR.Get("gmcm.FarmerPregnanciesWithFarmerPossible.tooltip"),
                            allowedValues: new[] { "Default", "Yes", "No" },
                            formatAllowedValue: val => TR.Get($"gmcm.BoolOverride.{val}"));

                        gmcm.AddTextOption(this.ModManifest,
                            getValue: () => GetOverrides().FarmerCanReceiveQuestions switch
                            {
                                null => "Default",
                                true => "Yes",
                                false => "No"
                            },
                            setValue: v =>
                            {
                                var overrides = CloneOverrides(GetOverrides());
                                overrides.FarmerCanReceiveQuestions = v switch
                                {
                                    "Yes" => true,
                                    "No" => false,
                                    _ => null
                                };
                                WriteFarmerOverridesToModData(farmer, overrides);
                            },
                            name: () => TR.Get("gmcm.FarmerCanReceiveQuestions.title"),
                            tooltip: () => TR.Get("gmcm.FarmerCanReceiveQuestions.tooltip"),
                            allowedValues: new[] { "Default", "Yes", "No" },
                            formatAllowedValue: val => TR.Get($"gmcm.BoolOverride.{val}"));
                    }

                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => GetOverrides().PregnancyChoiceSetting?.ToString() ?? "Default",
                        setValue: v =>
                        {
                            var overrides = CloneOverrides(GetOverrides());
                            overrides.PregnancyChoiceSetting = v switch
                            {
                                "Default" => null,
                                _ => Enum.TryParse<PregnancyChoiceMode>(v, out var mode) ? mode : null
                            };
                            WriteFarmerOverridesToModData(farmer, overrides);
                        },
                        name: () => TR.Get("gmcm.FarmerPregnancyChoiceSetting.title"),
                        tooltip: () => TR.Get("gmcm.FarmerPregnancyChoiceSetting.tooltip"),
                        allowedValues: new[] { "Default", nameof(PregnancyChoiceMode.VanillaBehavior), nameof(PregnancyChoiceMode.SpousePregnant), nameof(PregnancyChoiceMode.PlayerPregnant), nameof(PregnancyChoiceMode.AlwaysAdopt) },
                        formatAllowedValue: val => val == "Default"
                            ? TR.Get("gmcm.override.default", new { current = GetEffectivePregnancyChoiceSetting(farmer) })
                            : TR.Get($"gmcm.PregnancyChoiceSetting.{val}"));

                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => GetOverrides().EnableQuestionsForRoommates switch
                        {
                            null => "Default",
                            true => "Yes",
                            false => "No"
                        },
                        setValue: v =>
                        {
                            var overrides = CloneOverrides(GetOverrides());
                            overrides.EnableQuestionsForRoommates = v switch
                            {
                                "Yes" => true,
                                "No" => false,
                                _ => null
                            };
                            WriteFarmerOverridesToModData(farmer, overrides);
                        },
                        name: () => TR.Get("gmcm.FarmerEnableQuestionsForRoommates.title"),
                        tooltip: () => TR.Get("gmcm.FarmerEnableQuestionsForRoommates.tooltip"),
                        allowedValues: new[] { "Default", "Yes", "No" },
                        formatAllowedValue: val => val == "Default"
                            ? TR.Get("gmcm.override.default", new { current = GetEffectiveEnableQuestionsForRoommates(farmer) })
                            : TR.Get($"gmcm.BoolOverride.{val}"));

                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => GetOverrides().AllowRoommatePregnancies switch
                        {
                            null => "Default",
                            true => "Yes",
                            false => "No"
                        },
                        setValue: v =>
                        {
                            var overrides = CloneOverrides(GetOverrides());
                            overrides.AllowRoommatePregnancies = v switch
                            {
                                "Yes" => true,
                                "No" => false,
                                _ => null
                            };
                            WriteFarmerOverridesToModData(farmer, overrides);
                        },
                        name: () => TR.Get("gmcm.FarmerAllowRoommatePregnancies.title"),
                        tooltip: () => TR.Get("gmcm.FarmerAllowRoommatePregnancies.tooltip"),
                        allowedValues: new[] { "Default", "Yes", "No" },
                        formatAllowedValue: val => val == "Default"
                            ? TR.Get("gmcm.override.default", new { current = GetEffectiveAllowRoommatePregnancies(farmer) })
                            : TR.Get($"gmcm.BoolOverride.{val}"));

                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => GetOverrides().AdoptionSpouseQuestionMode?.ToString() ?? "Default",
                        setValue: v =>
                        {
                            var overrides = CloneOverrides(GetOverrides());
                            overrides.AdoptionSpouseQuestionMode = v switch
                            {
                                "Default" => null,
                                _ => Enum.TryParse<AdoptionSpouseQuestionMode>(v, out var mode) ? mode : null
                            };
                            WriteFarmerOverridesToModData(farmer, overrides);
                        },
                        name: () => TR.Get("gmcm.FarmerAdoptionSpouseQuestionMode.title"),
                        tooltip: () => TR.Get("gmcm.FarmerAdoptionSpouseQuestionMode.tooltip"),
                        allowedValues: new[]
                        {
                            "Default",
                            nameof(AdoptionSpouseQuestionMode.Vanilla),
                            nameof(AdoptionSpouseQuestionMode.OverwriteAdoptionDialogue),
                            nameof(AdoptionSpouseQuestionMode.Additional),
                            nameof(AdoptionSpouseQuestionMode.AllowPregnancies)
                        },
                        formatAllowedValue: val => val == "Default"
                            ? TR.Get("gmcm.override.default", new { current = GetEffectiveAdoptionSpouseQuestionMode(farmer) })
                            : TR.Get($"gmcm.AdoptionSpouseQuestionMode.{val}"));

                    gmcm.AddTextOption(this.ModManifest,
                        getValue: () => GetOverrides().ImpossiblePairingTarget?.ToString() ?? "Default",
                        setValue: v =>
                        {
                            var overrides = CloneOverrides(GetOverrides());
                            overrides.ImpossiblePairingTarget = v switch
                            {
                                "Default" => null,
                                _ => Enum.TryParse<ImpossiblePairingPregnantTarget>(v, out var target) ? target : null
                            };
                            WriteFarmerOverridesToModData(farmer, overrides);
                        },
                        name: () => TR.Get("gmcm.FarmerImpossiblePairingTarget.title"),
                        tooltip: () => TR.Get("gmcm.FarmerImpossiblePairingTarget.tooltip"),
                        allowedValues: new[]
                        {
                            "Default",
                            nameof(ImpossiblePairingPregnantTarget.Farmer),
                            nameof(ImpossiblePairingPregnantTarget.Partner)
                        },
                        formatAllowedValue: val => val == "Default"
                            ? TR.Get("gmcm.override.default", new { current = GetEffectiveImpossiblePairingTarget(farmer) })
                            : TR.Get($"gmcm.ImpossiblePairingTarget.{val}"));
                }
            }
            #endregion

            #region NPC Questions
            gmcm.AddPage(this.ModManifest, "questions_npc",
                () => TR.Get("gmcm.Page.QuestionsNPC.title"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest,
                () => TR.Get("gmcm.section.NPCQuestionConfig.title"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.NPCQuestionConfig.Paragraph.description"));
            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.O_EnableQuestionsForRoommates switch
                {
                    null => "Default",
                    true => "True",
                    false => "False"
                },
                setValue: v => Config.O_EnableQuestionsForRoommates = v switch
                {
                    "True" => true,
                    "False" => false,
                    _ => null
                },
                name: () => TR.Get("gmcm.EnableQuestionsForRoommates.title"),
                tooltip: () => TR.Get("gmcm.EnableQuestionsForRoommates.tooltip") +
                    (IsRoommateRomanceEnabledByAnyMod() ? $" ({TR.Get("gmcm.override.autodetected")})" : ""),
                allowedValues: new[] { "Default", "True", "False" },
                formatAllowedValue: val => val == "Default"
                    ? TR.Get("gmcm.override.default", new { current = GetEffectiveEnableQuestionsForRoommates() })
                    : TR.Get($"gmcm.override.{val}"));

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.O_AllowRoommatePregnancies switch
                {
                    null => "Default",
                    true => "True",
                    false => "False"
                },
                setValue: v => Config.O_AllowRoommatePregnancies = v switch
                {
                    "True" => true,
                    "False" => false,
                    _ => null
                },
                name: () => TR.Get("gmcm.AllowRoommatePregnancies.title"),
                tooltip: () => TR.Get("gmcm.AllowRoommatePregnancies.tooltip") +
                    (IsRoommateRomanceEnabledByAnyMod() ? $" ({TR.Get("gmcm.override.autodetected")})" : ""),
                allowedValues: new[] { "Default", "True", "False" },
                formatAllowedValue: val => val == "Default"
                    ? TR.Get("gmcm.override.default", new { current = GetEffectiveAllowRoommatePregnancies() })
                    : TR.Get($"gmcm.override.{val}"));

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.AdoptionSpouseQuestionMode.ToString(),
                setValue: v =>
                {
                    if (Enum.TryParse<AdoptionSpouseQuestionMode>(v, out var mode))
                        Config.AdoptionSpouseQuestionMode = mode;
                },
                name: () => TR.Get("gmcm.AdoptionSpouseQuestionMode.title"),
                tooltip: () => TR.Get("gmcm.AdoptionSpouseQuestionMode.tooltip"),
                allowedValues: new[]
                {
                    nameof(AdoptionSpouseQuestionMode.Vanilla),
                    nameof(AdoptionSpouseQuestionMode.OverwriteAdoptionDialogue),
                    nameof(AdoptionSpouseQuestionMode.Additional),
                    nameof(AdoptionSpouseQuestionMode.AllowPregnancies)
                },
                formatAllowedValue: val => TR.Get($"gmcm.AdoptionSpouseQuestionMode.{val}"));
            if (!Mod.Pregnancy.HasPregnancyChoice)
            {
                gmcm.AddTextOption(this.ModManifest,
                    getValue: () => Config.PregnancyChoiceSetting.ToString(),
                    setValue: v =>
                    {
                        if (Enum.TryParse<PregnancyChoiceMode>(v, out var mode))
                        {
                            Config.PregnancyChoiceSetting = mode;
                        }
                    },
                    name: () => TR.Get("gmcm.PregnancyChoiceSetting.title"),
                    tooltip: () => TR.Get("gmcm.PregnancyChoiceSetting.tooltip"),
                    allowedValues: new[]
                    {
                        nameof(PregnancyChoiceMode.VanillaBehavior),
                        nameof(PregnancyChoiceMode.SpousePregnant),
                        nameof(PregnancyChoiceMode.PlayerPregnant),
                        nameof(PregnancyChoiceMode.AlwaysAdopt)
                    },
                    formatAllowedValue: val => TR.Get($"gmcm.PregnancyChoiceSetting.{val}"));
            }

            gmcm.AddTextOption(this.ModManifest,
                getValue: () => Config.ImpossiblePairingTarget.ToString(),
                setValue: v =>
                {
                    if (Enum.TryParse<ImpossiblePairingPregnantTarget>(v, out var target))
                        Config.ImpossiblePairingTarget = target;
                },
                name: () => TR.Get("gmcm.ImpossiblePairingTarget.title"),
                tooltip: () => TR.Get("gmcm.ImpossiblePairingTarget.tooltip"),
                allowedValues: new[]
                {
                    nameof(ImpossiblePairingPregnantTarget.Farmer),
                    nameof(ImpossiblePairingPregnantTarget.Partner)
                },
                formatAllowedValue: val => TR.Get($"gmcm.ImpossiblePairingTarget.{val}"));

            gmcm.AddBoolOption(this.ModManifest,
                getValue: () => Config.AllowQuestionAtMaxChildren,
                setValue: v => Config.AllowQuestionAtMaxChildren = v,
                name: () => TR.Get("gmcm.AllowQuestionAtMaxChildren.title"),
                tooltip: () => TR.Get("gmcm.AllowQuestionAtMaxChildren.tooltip"));
            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Page.customQuestions.header")
            );
            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.Page.QuestionsNPC.description"));


            for (int i = 0; i < 16; i++)
            {
                int index = i;
                RegisterNPCQuestion(index + 1,
                    () => Config.NpcQuestions[index].Condition,
                    v => Config.NpcQuestions[index].Condition = v,
                    () => Config.NpcQuestions[index].Enabled,
                    v => Config.NpcQuestions[index].Enabled = v,
                    () => Config.NpcQuestions[index].Text,
                    v => Config.NpcQuestions[index].Text = v ?? "");
            }


            for (int i = 0; i < 16; i++)
            {
                int index = i;
                RegisterNPCQuestionConditionPage(index + 1,
                    () => Config.NpcQuestions[index].Condition,
                    () => Config.NpcQuestions[index].Season, v => Config.NpcQuestions[index].Season = v,
                    () => Config.NpcQuestions[index].Festival, v => Config.NpcQuestions[index].Festival = v,
                    () => Config.NpcQuestions[index].Weather, v => Config.NpcQuestions[index].Weather = v,
                    () => Config.NpcQuestions[index].Weekday, v => Config.NpcQuestions[index].Weekday = v,
                    () => Config.NpcQuestions[index].EventId, v => Config.NpcQuestions[index].EventId = v ?? "",
                    () => Config.NpcQuestions[index].MailFlag, v => Config.NpcQuestions[index].MailFlag = v ?? "",
                    () => Config.NpcQuestions[index].CustomGSQ, v => Config.NpcQuestions[index].CustomGSQ = v ?? "",
                    () => Config.NpcQuestions[index].Achievement, v => Config.NpcQuestions[index].Achievement = v,
                    () => Config.NpcQuestions[index].MinHeartLevel, v => Config.NpcQuestions[index].MinHeartLevel = v,
                    () => Config.NpcQuestions[index].ExactHeartLevel, v => Config.NpcQuestions[index].ExactHeartLevel = v);
            }
            #endregion

            #region Player Questions
            gmcm.AddPage(this.ModManifest, "questions_player",
                () => TR.Get("gmcm.Page.QuestionsPlayer.title"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.Page.QuestionsPlayer.description"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Page.customQuestions.header")
            );

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));


            for (int i = 0; i < 16; i++)
            {
                int index = i;
                RegisterPlayerQuestion(index + 1,
                    () => Config.PlayerQuestions[index].Condition,
                    v => Config.PlayerQuestions[index].Condition = v,
                    () => Config.PlayerQuestions[index].Enabled,
                    v => Config.PlayerQuestions[index].Enabled = v,
                    () => Config.PlayerQuestions[index].Text,
                    v => Config.PlayerQuestions[index].Text = v ?? "");
            }


            for (int i = 0; i < 16; i++)
            {
                int index = i;
                RegisterPlayerQuestionConditionPage(index + 1,
                    () => Config.PlayerQuestions[index].Condition,
                    () => Config.PlayerQuestions[index].Season, v => Config.PlayerQuestions[index].Season = v,
                    () => Config.PlayerQuestions[index].Festival, v => Config.PlayerQuestions[index].Festival = v,
                    () => Config.PlayerQuestions[index].Weather, v => Config.PlayerQuestions[index].Weather = v,
                    () => Config.PlayerQuestions[index].Weekday, v => Config.PlayerQuestions[index].Weekday = v,
                    () => Config.PlayerQuestions[index].EventId, v => Config.PlayerQuestions[index].EventId = v ?? "",
                    () => Config.PlayerQuestions[index].MailFlag, v => Config.PlayerQuestions[index].MailFlag = v ?? "",
                    () => Config.PlayerQuestions[index].CustomGSQ, v => Config.PlayerQuestions[index].CustomGSQ = v ?? "",
                    () => Config.PlayerQuestions[index].Achievement, v => Config.PlayerQuestions[index].Achievement = v);
            }
            #endregion

            gmcm.AddPage(this.ModManifest, infoPageId, () => TR.Get("gmcm.Info.title"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Info.section.overview.title"),
                () => TR.Get("gmcm.Info.section.overview.tooltip")
            );
            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Info.section.core"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.core.intro"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.core.modes")
            );

            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.core.modes"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.core.random"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.core.random_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.core.incremental"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.core.incremental_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.core.cycle"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.core.cycle_indent"));


            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.questions"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.questions.conditions"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.questions.conditions_indent"));

            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.questions.types"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.questions.playernpc"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.questions.playernpc_indent"));

            gmcm.AddSubHeader(this.ModManifest,
                () => TR.Get("gmcm.Info.summary.questions.playerplayer"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.questions.playerplayer_indent"));


            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.asking"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.asking.frequency"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.asking.frequency_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.asking.hearts"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.asking.hearts_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.asking.modes"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.asking.modes_indent"));

            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));
            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Info.title.features"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.features.boosts"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.features.boosts_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.features.farmerovs"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.features.farmerovs_indent"));

            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Info.subheader.compat"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.compat"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.compat_indent"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.compat.hmk"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.compat.hmk_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.compat2"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.compat2_indent"));
            gmcm.AddParagraph(this.ModManifest,
                () => TR.Get("gmcm.spacer.description"));

            gmcm.AddSectionTitle(this.ModManifest,
                () => TR.Get("gmcm.Info.section.config.title"),
                () => TR.Get("gmcm.Info.section.config.tooltip"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.hostonly"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.hostonly.odds_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.local"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.local.intro"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.local.asking"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.local.asking_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.local.questions"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.local.questions_indent"));

            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.local.other"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.local.other_indent"));


            gmcm.AddSectionTitle(this.ModManifest, () => TR.Get("gmcm.Info.subheader.summary"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.multiplayer.note"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.multiplayer.note_indent"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.summary.multiplayer.note2"));
            AddIndentedParagraph(() => TR.Get("gmcm.Info.summary.multiplayer.note2_indent"));


            gmcm.AddSectionTitle(this.ModManifest,
                () => TR.Get("gmcm.Info.section.consolecommands.title"),
                () => TR.Get("gmcm.Info.section.consolecommands.tooltip"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.cc"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.cc.starttrying"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.cc.starttrying"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.cc.stoptrying"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.cc.stoptrying"));
            gmcm.AddSubHeader(this.ModManifest, () => TR.Get("gmcm.Info.subheader.cc.showfertility"));
            gmcm.AddParagraph(this.ModManifest, () => TR.Get("gmcm.Info.summary.cc.showfertility"));
        }

    #endregion

    internal void OnUpdateTicking(object? sender, UpdateTickingEventArgs e)
    {
        bool isMenuOpen = Game1.activeClickableMenu != null;
        bool isPoeGmcmMenuOpen = false;

        if (isMenuOpen && Integrations.GmcmApi != null && _scrollStateManager != null)
        {
            try
            {
                isPoeGmcmMenuOpen = _scrollStateManager.IsPoeGmcmMenuOpen();
            }
            catch (Exception ex)
            {
                this.LogDebuggingInfo($"Menu open check failed: {ex.Message}");
            }
        }

        if (!isMenuOpen)
        {
            Mod.Multiplayer.ProcessPendingMpConfigSync(isPoeGmcmMenuOpen: false);
            _scrollStateManager?.ClearAll();
            return;
        }

        if (Integrations.GmcmApi != null && _scrollStateManager != null)
        {
            try
            {
                if (_scrollStateManager.IsPoeGmcmMenuOpen())
                {
                    if (_needsGmcmRebuild)
                    {
                        string? targetPage = _scrollStateManager.LastOpenPage;
                        if (Integrations.GmcmApi.TryGetCurrentMenu(out IManifest currentMenuMod,
                                out string? currentMenuPage))
                            targetPage = currentMenuPage ?? targetPage;

                        RegisterConfigMenu();
                        _needsGmcmRebuild = false;
                        Integrations.GmcmApi.OpenModMenu(ModManifest);

                        if (!string.IsNullOrEmpty(targetPage))
                            ScheduleNavigationWithScrollRestore(targetPage);
                        else
                            _scrollStateManager.ScheduleRestoreFromSaved(null);

                        return;
                    }

                    if (Integrations.GmcmApi.TryGetCurrentMenu(out IManifest activeMenuMod,
                            out string? activeMenuPage))
                    {
                        string? lastPage = _scrollStateManager.LastOpenPage;
                        bool pageChanged = activeMenuPage != lastPage;

                        _scrollStateManager.TrackScrollPositionForCurrentPage(activeMenuPage);

                        if (pageChanged)
                        {
                            _scrollStateManager.OnPageChanged(lastPage, activeMenuPage);

                            string? redirectPage = _scrollStateManager.GetRedirectPage(activeMenuPage, lastPage);
                            if (redirectPage != null)
                            {
                                _scrollStateManager.LastOpenPage = redirectPage;
                                Integrations.GmcmApi.OpenModMenu(ModManifest);
                                ScheduleNavigationWithScrollRestore(redirectPage);
                                return;
                            }
                        }
                    }
                }
                else
                {
                    _scrollStateManager.LastOpenPage = null;
                }
            }
            catch (Exception ex)
            {
                this.LogDebuggingInfo($"Menu update failed: {ex.Message}");
            }
        }

        if (_pendingMenuReopen && --_reopenTicksRemaining <= 0)
        {
            _pendingMenuReopen = false;
            string? targetPage = _pendingMenuReopenPage ?? _scrollStateManager?.LastOpenPage;
            _pendingMenuReopenPage = null;

            RegisterConfigMenu();
            Integrations.GmcmApi?.OpenModMenu(ModManifest);

            if (!string.IsNullOrEmpty(targetPage))
                ScheduleNavigationWithScrollRestore(targetPage);
            else
                _scrollStateManager?.ScheduleRestoreFromSaved(null);
        }

        _scrollStateManager?.ProcessTick();
        Mod.Multiplayer.ProcessPendingMpConfigSync(isPoeGmcmMenuOpen);
    }

    internal void ResetForTitle()
    {
        _scrollStateManager?.ClearAll();
        _textBoxManager?.Dispose();
        _textBoxManager = null;
        _pendingMenuReopen = false;
        _pendingMenuReopenPage = null;
        _reopenTicksRemaining = 0;
        _needsGmcmRebuild = false;
    }

    private void ScheduleNavigationWithScrollRestore(string targetPage)
    {
        int attempts = 0;

        void NavigateRetry(object? s, UpdateTickedEventArgs args)
        {
            attempts++;

            if (attempts > 120)
            {
                Helper.Events.GameLoop.UpdateTicked -= NavigateRetry;
                return;
            }

            if (attempts < 5) return;

            if (TryNavigateToPage(targetPage))
            {
                Helper.Events.GameLoop.UpdateTicked -= NavigateRetry;
                _scrollStateManager?.ScheduleRestoreFromSaved(targetPage);
            }
        }

        Helper.Events.GameLoop.UpdateTicked += NavigateRetry;
    }

    private bool TryNavigateToPage(string pageId)
    {
        if (string.IsNullOrEmpty(pageId)) return true;
        if (Integrations.GmcmApi == null || !Integrations.GmcmApi.TryGetCurrentMenu(out IManifest mod, out string? _) ||
            mod.UniqueID != ModId)
            return false;
        IClickableMenu? menu = FindActiveGmcmMenu();
        if (menu == null) return false;

        try
        {
            Type menuType = menu.GetType();
            FieldInfo? openPageField = menuType.GetField("OpenPage",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            Action<string>? openPageAction = openPageField?.GetValue(menu) as Action<string>
                                             ?? menuType.GetProperty("OpenPage",
                                                     BindingFlags.NonPublic | BindingFlags.Instance |
                                                     BindingFlags.Public)
                                                 ?.GetValue(menu) as Action<string>;

            if (openPageAction != null)
            {
                openPageAction.Invoke(pageId);
                return true;
            }
        }
        catch (Exception ex)
        {
            this.LogDebuggingInfo($"NavigateToPage failed: {ex.Message}");
        }

        return false;
    }

    private IClickableMenu? FindActiveGmcmMenu()
    {
        try
        {
            Assembly? gmcmAssembly = Integrations.GmcmApi?.GetType().Assembly;
            Type? gmcmModType = gmcmAssembly?.GetType("GenericModConfigMenu.Mod");
            PropertyInfo? activeMenuProp =
                gmcmModType?.GetProperty("ActiveConfigMenu", BindingFlags.Public | BindingFlags.Static);
            if (activeMenuProp?.GetValue(null) is IClickableMenu menu)
                return menu;
        }
        catch (Exception ex)
        {
            this.LogDebuggingInfo($"FindGmcmMenu failed: {ex.Message}");
        }

        IClickableMenu? root = Game1.activeClickableMenu;
        if (root == null) return null;
        if (root is TitleMenu) root = TitleMenu.subMenu;

        IClickableMenu? current = root;
        int safety = 0;
        while (current != null && safety++ < 10)
        {
            string typeName = current.GetType().FullName ?? "";
            if (typeName.Contains("GenericModConfigMenu") &&
                (typeName.Contains("SpecificModConfigMenu") || typeName.Contains("ModConfigMenu")))
                return current;

            IClickableMenu? child = current.GetChildMenu();
            if (child == null) break;
            current = child;
        }

        return null;
    }
}
}
