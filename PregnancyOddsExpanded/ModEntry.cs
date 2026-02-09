using StardewModdingAPI;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded
{
    public sealed class ModEntry : Mod
    {
        internal const string ModId = "camiska.PregnancyOddsExpanded";

        private static IMonitor? _monitor;
        internal static ModEntry context = null!;
        internal static IModHelper _helper = null!;
        internal static ModConfig Config = null!;

        internal PregnancyManager Pregnancy { get; private set; } = null!;
        internal MultiplayerManager Multiplayer { get; private set; } = null!;
        internal ConfigMenuManager ConfigMenu { get; private set; } = null!;
        internal ModEventManager Events { get; private set; } = null!;
        internal PatchManager Patches { get; private set; } = null!;
        internal GameStateQueryManager GameStateQueries { get; private set; } = null!;
        internal IntegrationManager Integrations { get; private set; } = null!;

        public static IMonitor SMonitor => _monitor!;
        public static IModHelper SHelper => _helper;

        public override object? GetApi()
        {
            return new PregnancyOddsExpandedAPI(this);
        }

        public override void Entry(IModHelper helper)
        {
            context = this;
            _monitor = Monitor;
            _helper = helper;

            Config = Helper.ReadConfig<ModConfig>();

            Pregnancy = new PregnancyManager(this);
            Multiplayer = new MultiplayerManager(this);
            ConfigMenu = new ConfigMenuManager(this);
            Events = new ModEventManager(this);
            Patches = new PatchManager(this);
            GameStateQueries = new GameStateQueryManager(this);
            Integrations = new IntegrationManager(this);

            Pregnancy.EnsureQuestionSlots(Config);

            Pregnancy.DetectInstalledMods();
            ConfigMenu.InitializeManagers();
            Pregnancy.RegisterConsoleCommands();
            Events.RegisterEvents();

            if (!Pregnancy.HasHaveMoreKids)
                Patches.ApplyHarmonyPatches();
        }
    }
}
