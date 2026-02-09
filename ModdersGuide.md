# Modders Guide

A brief overview of what this mod adds that other modders can use: console commands, GSQs, and the public API.

## Console commands

You can run these console commands in the SMAPI console. They all require a save to be loaded.

### `camiska.POE_stoptrying`
- Stops the current player from passively trying for a baby.
- If the host’s `TryingForBabyMode` is set to `AskAtNight`, this command won’t do anything and will log that nothing changed.

### `camiska.POE_starttrying`
- Sets the current player to passively trying for a baby (used in “Ask once, then passive” mode).
- If the host’s `TryingForBabyMode` is `AskAtNight`, it will log that nothing changed.

### `camiska.POE_showfertility`
- Logs fertility/cycle info for eligible players and NPC spouses.



## Game State Queries



### `camiska.PregnancyOddsExpanded_IS_PREGNANT`
**`camiska.PregnancyOddsExpanded_IS_PREGNANT <targetType> [targetName] [partnerName] [minDaysPregnant] [maxDaysPregnant]`**

- `targetType`: `Farmer` or `NPC`
- `targetName`: `Current`, `Host`, `Any`, or a specific name (default: `Current` for `Farmer`)
- `partnerName`: optional filter for a specific partner
- `minDaysPregnant` / `maxDaysPregnant`: optional day range (0–14)



### `camiska.PregnancyOddsExpanded_DAYS_PREGNANT`
**`camiska.PregnancyOddsExpanded_DAYS_PREGNANT <targetType> [targetName] [partnerName] <comparison> <value>`**

- `targetType`: `Farmer` or `NPC`
- `comparison`: `==`, `!=`, `<`, `<=`, `>`, `>=`

Examples:
- `camiska.PregnancyOddsExpanded_DAYS_PREGNANT Farmer >= 7`
- `camiska.PregnancyOddsExpanded_DAYS_PREGNANT Farmer Current >= 7`
- `camiska.PregnancyOddsExpanded_DAYS_PREGNANT Farmer Current Penny >= 7`



### `camiska.PregnancyOddsExpanded_DAYS_UNTIL_BIRTH`
**`camiska.PregnancyOddsExpanded_DAYS_UNTIL_BIRTH <targetType> [targetName] [partnerName] <comparison> <value>`**

- `targetType`: `Farmer` or `NPC`
- `comparison`: `==`, `!=`, `<`, `<=`, `>`, `>=`



### `camiska.PregnancyOddsExpanded_IS_IN_FERTILE_WINDOW`
**`camiska.PregnancyOddsExpanded_IS_IN_FERTILE_WINDOW [targetType] [targetName]`**

- `targetType`: `Farmer` or `NPC` (default: `Farmer`)
- `targetName`: `Current`, `Host`, or a specific name (default: `Current`)

Returns `true` if the target is currently in the fertile window (Cycle mode only).



### `camiska.PregnancyOddsExpanded_IS_TRYING_FOR_BABY`
**`camiska.PregnancyOddsExpanded_IS_TRYING_FOR_BABY [targetName]`**

- `targetName`: `Current`, `Host`, or a specific farmer name (default: `Current`)

Returns `true` if the farmer is currently passively trying for a baby.



### `camiska.PregnancyOddsExpanded_PREGNANCY_MODE`
**`camiska.PregnancyOddsExpanded_PREGNANCY_MODE [mode]`**

- `mode`: `Cycle`, `NormalRng`, or `Incremental` (optional)

If `mode` is provided, returns `true` only if it matches. If omitted, returns `true` (useful as an “is the mod active” check).



### `camiska.PregnancyOddsExpanded_RECEIVES_QUESTIONS`
**`camiska.PregnancyOddsExpanded_RECEIVES_QUESTIONS [targetName]`**

Returns `true` if that farmer can receive pregnancy questions.



### `camiska.PregnancyOddsExpanded_CAN_HAVE_PREGNANCIES`
**`camiska.PregnancyOddsExpanded_CAN_HAVE_PREGNANCIES [targetName]`**

Returns `true` if pregnancies with that farmer are possible.



## API

Use `Helper.ModRegistry.GetApi<IPregnancyOddsExpandedAPI>("camiska.PregnancyOddsExpanded")` to fetch the API.
You can copy the `IPregnancyOddsExpandedAPI.cs` into your mod if you want to use it, the XML documentation there explains more about it.

### Query current state
- `bool IsEnabledForNPCMarriages()`
- `bool IsEnabledForPlayerMarriages()`
- `bool IsTryingForBaby(Farmer farmer)`
- `int GetCurrentPregnancyChance(Farmer farmer, bool isPlayerPlayer)`
- `bool IsInFertileWindow(Farmer farmer)`

### Fertility cycle info
- `(int start, int end)? GetFertileWindow(Farmer farmer)`
- `(int start, int end)? GetNpcFertileWindow(NPC spouse)`

### Farmer state queries
- `bool GetFarmerCanReceiveQuestions(Farmer farmer)`
- `bool GetPregnanciesWithFarmerPossible(Farmer farmer)`
- `string GetPregnancyMode()`
- `int GetMinHeartsForPregnancy(Farmer? farmer = null)`
- `double GetCurrentAskChance(Farmer farmer, bool isPlayerPlayer)`

### Pregnancy status
- `bool IsPregnant(Farmer farmer)`
- `bool IsPregnantWith(Farmer farmer, string partnerName)`
- `bool IsNpcPregnant(NPC npc)`
- `PregnancyInfo? GetPregnancyInfo(Farmer farmer, string? partnerName = null)`
- `PregnancyInfo? GetNpcPregnancyInfo(NPC npc)`
- `int GetDaysPregnant(Farmer farmer)`
- `int GetDaysUntilBirth(Farmer farmer)`

### Configuration settings
- `bool GetEnableQuestionsForRoommates(Farmer? farmer = null)`
- `bool GetAllowRoommatePregnancies(Farmer? farmer = null)`
- `string GetAdoptionSpouseQuestionMode(Farmer? farmer = null)`
- `string GetPregnancyChoiceSetting(Farmer? farmer = null)`
- `string GetImpossiblePairingTarget(Farmer? farmer = null)`

- `void ClearScheduledQuestions()`



