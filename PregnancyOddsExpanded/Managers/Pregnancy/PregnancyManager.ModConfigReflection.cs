using System;
using System.Reflection;
using StardewModdingAPI;
using StardewValley;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded
{

    internal sealed partial class PregnancyManager
    {
        private bool _reflectionInitialized;
        private bool? _freeLove_RoommateRomance;
        private bool? _freeLove_GayPregnancies;
        private int? _freeLove_MaxChildren;

        private bool? _polySweet_RoommateRomance;
        private bool? _polySweet_GayPregnancies;
        private int? _polySweet_MaxChildren;

        private bool? _plannedParenthood_RoommatePregnancy;
        private int? _plannedParenthood_MinHearts;

        private int? _pregnancyChoice_PregnancyType;

        internal void ResetReflectionCache()
        {
            _reflectionInitialized = false;
            _freeLove_RoommateRomance = null;
            _freeLove_GayPregnancies = null;
            _freeLove_MaxChildren = null;
            _polySweet_RoommateRomance = null;
            _polySweet_GayPregnancies = null;
            _polySweet_MaxChildren = null;
            _plannedParenthood_RoommatePregnancy = null;
            _plannedParenthood_MinHearts = null;
            _pregnancyChoice_PregnancyType = null;
        }


        internal void InitializeModConfigReflection()
        {
            if (_reflectionInitialized)
                return;

            _reflectionInitialized = true;

            try
            {
                ReadFreeLoveConfig();
                ReadPolyamorySweetLoveConfig();
                ReadPlannedParenthoodConfig();
                ReadPregnancyChoiceConfig();
                ApplyConfigAdaptations();

            }
            catch (Exception ex)
            {
                Log.Warn($"Error initializing mod config reflection: {ex.Message}");
            }
        }

        #region FreeLove Config Reading

        private void ReadFreeLoveConfig()
        {
            if (!_hasFreeLove)
                return;

            try
            {
                Log.Debug("Reflection: Attempting to read FreeLove config...");
                object? result = TryGetModConfig("aedenthorn.FreeLove");
                if (result == null)
                {
                    Log.Debug("Reflection: FreeLove config object is null.");
                    return;
                }

                _freeLove_RoommateRomance = TryGetConfigProperty<bool>(result, "RoommateRomance");
                _freeLove_GayPregnancies = TryGetConfigProperty<bool>(result, "GayPregnancies");
                _freeLove_MaxChildren = TryGetConfigProperty<int>(result, "MaxChildren");

                Monitor.Log(
                    $"Reflection: FreeLove config: RoommateRomance={_freeLove_RoommateRomance}, GayPregnancies={_freeLove_GayPregnancies}, MaxChildren={_freeLove_MaxChildren}");
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not read FreeLove config: {ex.Message}");
            }
        }

        public bool GetFreeLoveRoommateRomance() => _freeLove_RoommateRomance ?? false;
        public bool GetFreeLoveGayPregnancies() => _freeLove_GayPregnancies ?? false;
        public int GetFreeLoveMaxChildren() => _freeLove_MaxChildren ?? 2;

        #endregion

        #region PolyamorySweetLove Config Reading

        private void ReadPolyamorySweetLoveConfig()
        {
            if (!_hasPolyamorySweetLove)
                return;

            try
            {
                Log.Debug("Attempting to read PolyamorySweetLove config...");
                object? result = TryGetModConfig("ApryllForever.PolyamorySweetLove");
                if (result == null)
                {
                    Log.Debug("PolyamorySweetLove config object is null.");
                    return;
                }

                _polySweet_RoommateRomance = TryGetConfigProperty<bool>(result, "RoommateRomance");
                _polySweet_GayPregnancies = TryGetConfigProperty<bool>(result, "GayPregnancies");
                _polySweet_MaxChildren = TryGetConfigProperty<int>(result, "MaxChildren");

                Monitor.Log(
                    $"PolyamorySweetLove config: RoommateRomance={_polySweet_RoommateRomance}, GayPregnancies={_polySweet_GayPregnancies}, MaxChildren={_polySweet_MaxChildren}");
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not read PolyamorySweetLove config: {ex.Message}");
            }
        }

        public bool GetPolySweetRoommateRomance() => _polySweet_RoommateRomance ?? false;
        public bool GetPolySweetGayPregnancies() => _polySweet_GayPregnancies ?? false;
        public int GetPolySweetMaxChildren() => _polySweet_MaxChildren ?? 2;

        #endregion

        #region PlannedParenthood Config Reading

        private void ReadPlannedParenthoodConfig()
        {
            if (!_hasPlannedParenthood)
                return;

            try
            {
                Log.Debug("Attempting to read PlannedParenthood config...");
                object? result = TryGetModConfig("aedenthorn.PlannedParenthood");
                if (result == null)
                {
                    Log.Debug("PlannedParenthood config object is null.");
                    return;
                }

                _plannedParenthood_RoommatePregnancy = TryGetConfigProperty<bool>(result, "RoommatePregnancy");
                _plannedParenthood_MinHearts = TryGetConfigProperty<int>(result, "MinHearts");

                Monitor.Log(
                    $"PlannedParenthood config: RoommatePregnancy={_plannedParenthood_RoommatePregnancy}, MinHearts={_plannedParenthood_MinHearts}");
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not read PlannedParenthood config: {ex.Message}");
            }
        }

        public bool GetPlannedParenthoodRoommatePregnancy() => _plannedParenthood_RoommatePregnancy ?? false;

        #endregion

        #region PregnancyChoice Config Reading

        private void ReadPregnancyChoiceConfig()
        {
            if (!_hasPregnancyChoice)
                return;

            try
            {
                Log.Debug("Attempting to read PregnancyChoice config...");
                object? result = TryGetModConfig("Hana.PregnancyChoice");
                if (result == null)
                {
                    Log.Debug("PregnancyChoice config object is null.");
                    return;
                }

                _pregnancyChoice_PregnancyType = TryGetConfigProperty<int>(result, "PregnancyType");

                Log.Trace($"PregnancyChoice config: PregnancyType={_pregnancyChoice_PregnancyType}");
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not read PregnancyChoice config: {ex.Message}");
            }
        }

        internal PregnancyChoiceMode GetPregnancyChoiceConfigValue()
        {
            if (!_hasPregnancyChoice || _pregnancyChoice_PregnancyType == null)
                return PregnancyChoiceMode.None;

            return _pregnancyChoice_PregnancyType switch
            {
                0 => PregnancyChoiceMode.VanillaBehavior,
                1 => PregnancyChoiceMode.SpousePregnant,
                2 => PregnancyChoiceMode.PlayerPregnant,
                3 => PregnancyChoiceMode.AlwaysAdopt,
                _ => PregnancyChoiceMode.VanillaBehavior
            };
        }

        #endregion

        #region Reflection Helpers

        private object? TryGetModConfig(string modUniqueId)
        {
            try
            {
                if (!Helper.ModRegistry.IsLoaded(modUniqueId))
                {
                    Log.Trace($"{modUniqueId} is not loaded.");
                    return null;
                }

                IModInfo? modInfo = Helper.ModRegistry.Get(modUniqueId);
                if (modInfo == null)
                {
                    Log.Trace($"Could not get IModInfo for {modUniqueId}.");
                    return null;
                }

                object? modInstance = null;
                Type modInfoType = modInfo.GetType();
                PropertyInfo? modProperty = modInfoType.GetProperty("Mod",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (modProperty != null)
                {
                    modInstance = modProperty.GetValue(modInfo);
                    Log.Trace(
                        $"Got mod instance via Mod property for {modUniqueId}: {modInstance?.GetType().FullName ?? "null"}");
                }

                if (modInstance == null)
                {
                    Log.Trace($"Could not get mod instance for {modUniqueId}.");
                    return null;
                }

                object? configObj = null;
                Type modType = modInstance.GetType();
                FieldInfo? staticConfigField = modType.GetField("Config", BindingFlags.Public | BindingFlags.Static);
                if (staticConfigField != null)
                {
                    configObj = staticConfigField.GetValue(null);
                    Log.Trace($"Got Config via static field for {modUniqueId}");
                }

                if (configObj == null)
                {
                    FieldInfo? instanceConfigField = modType.GetField("Config",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (instanceConfigField != null)
                    {
                        configObj = instanceConfigField.GetValue(modInstance);
                        Log.Trace($"Got Config via instance field for {modUniqueId}");
                    }
                }

                if (configObj == null)
                {
                    PropertyInfo? configProp = modType.GetProperty("Config",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (configProp != null)
                    {
                        configObj = configProp.GetValue(modInstance);
                        Log.Trace($"Got Config via instance property for {modUniqueId}");
                    }
                }

                if (configObj == null)
                {
                    PropertyInfo? staticConfigProp =
                        modType.GetProperty("Config", BindingFlags.Public | BindingFlags.Static);
                    if (staticConfigProp != null)
                    {
                        configObj = staticConfigProp.GetValue(null);
                        Log.Trace($"Got Config via static property for {modUniqueId}");
                    }
                }

                if (configObj == null)
                {
                    Log.Warn(
                        $"Could not find Config field/property on {modUniqueId} ({modType.FullName}).");
                }
                else
                {
                    Log.Trace(
                        $"Successfully got config object for {modUniqueId}: {configObj.GetType().FullName}");
                }

                return configObj;
            }
            catch (Exception ex)
            {
                Log.Warn($"TryGetModConfig failed for {modUniqueId}: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }


        private T? TryGetConfigProperty<T>(object configObj, string propertyName) where T : struct
        {
            try
            {
                Type configType = configObj.GetType();
                PropertyInfo? prop = configType.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.PropertyType == typeof(T))
                {
                    object? value = prop.GetValue(configObj);
                    Log.Trace($"Read {propertyName}={value} from config (property)");
                    return (T?)value;
                }

                FieldInfo? field = configType.GetField(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (field != null && field.FieldType == typeof(T))
                {
                    object? value = field.GetValue(configObj);
                    Log.Trace($"Read {propertyName}={value} from config (field)");
                    return (T?)value;
                }

                Log.Warn(
                    $"Could not find {propertyName} of type {typeof(T).Name} on config {configType.FullName}");
                return null;
            }
            catch (Exception ex)
            {
                Log.Trace($"TryGetConfigProperty failed for {propertyName}: {ex.Message}");
                return null;
            }
        }

        #endregion

        #region Config Adaptation

        private void ApplyConfigAdaptations()
        {
        }

        #endregion

        #region Compat Helper Methods

        internal bool IsRoommateRomanceEnabledByAnyMod(ModConfig? config = null)
        {
            config ??= Config;

            if (config.O_EnableQuestionsForRoommates == true || config.O_AllowRoommatePregnancies == true)
                return true;

            return GetPolySweetRoommateRomance() || GetPlannedParenthoodRoommatePregnancy() ||
                   GetFreeLoveRoommateRomance();
        }

        public bool IsGayPregnancyEnabledByAnyMod()
        {
            if (GetPolySweetGayPregnancies())
                return true;
            return GetFreeLoveGayPregnancies();
        }


        public int GetEffectiveMaxChildrenFromMods()
        {
            int max = 2;

            if (_hasFreeLove)
            {
                int freeLoveMax = GetFreeLoveMaxChildren();
                if (freeLoveMax > max)
                    max = freeLoveMax;
            }

            if (_hasPolyamorySweetLove)
            {
                int polySweetMax = GetPolySweetMaxChildren();
                if (polySweetMax > max)
                    max = polySweetMax;
            }

            return max;
        }


        public int GetEffectiveMinHeartsFromMods(Farmer? farmer = null)
        {
            var config = GetConfig(farmer);
            if (config.O_MinHeartsToAskForBaby != null)
                return config.O_MinHeartsToAskForBaby.Value;
            if (_hasPlannedParenthood && _plannedParenthood_MinHearts != null)
                return _plannedParenthood_MinHearts.Value;

            return config.MinHeartsToAskForBaby;
        }


        public bool GetEffectiveEnableQuestionsForRoommates(Farmer? farmer = null)
        {
            var overrides = GetFarmerOverrides(farmer);
            if (overrides.EnableQuestionsForRoommates != null)
                return overrides.EnableQuestionsForRoommates.Value;

            var config = GetConfig(farmer);
            if (config.O_EnableQuestionsForRoommates != null)
                return config.O_EnableQuestionsForRoommates.Value;

            if (config.EnableQuestionsForRoommates)
                return true;

            return IsRoommateRomanceEnabledByAnyMod(config);
        }


        public bool GetEffectiveAllowRoommatePregnancies(Farmer? farmer = null)
        {
            var overrides = GetFarmerOverrides(farmer);
            if (overrides.AllowRoommatePregnancies != null)
                return overrides.AllowRoommatePregnancies.Value;

            var config = GetConfig(farmer);
            if (config.O_AllowRoommatePregnancies != null)
                return config.O_AllowRoommatePregnancies.Value;

            if (config.AllowRoommatePregnancies)
                return true;

            return IsRoommateRomanceEnabledByAnyMod(config);
        }


        internal PregnancyChoiceMode GetEffectivePregnancyChoiceSetting(Farmer? farmer = null)
        {
            var config = GetConfig(farmer);
            if (config.O_PregnancyChoiceSetting != null)
                return config.O_PregnancyChoiceSetting.Value;

            if (_hasPregnancyChoice)
                return GetPregnancyChoiceConfigValue();

            return config.PregnancyChoiceSetting;
        }


        internal AdoptionSpouseQuestionMode GetEffectiveAdoptionSpouseQuestionMode(Farmer? farmer = null)
        {
            var overrides = GetFarmerOverrides(farmer);
            if (overrides.AdoptionSpouseQuestionMode != null)
                return overrides.AdoptionSpouseQuestionMode.Value;

            return GetConfig(farmer).AdoptionSpouseQuestionMode;
        }


        internal ImpossiblePairingPregnantTarget GetEffectiveImpossiblePairingTarget(Farmer? farmer = null)
        {
            var overrides = GetFarmerOverrides(farmer);
            if (overrides.ImpossiblePairingTarget != null)
                return overrides.ImpossiblePairingTarget.Value;

            return GetConfig(farmer).ImpossiblePairingTarget;
        }

        #endregion
    }
}
