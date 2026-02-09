using StardewModdingAPI;
using PregnancyOddsExpanded.Infrastructure;

namespace PregnancyOddsExpanded;

internal abstract class ModManagerBase
{
    protected ModEntry Mod { get; }

    protected IModHelper Helper => Mod.Helper;
    protected IMonitor Monitor => Mod.Monitor;
    protected IManifest ModManifest => Mod.ModManifest;
    protected ModConfig Config => ModEntry.Config;
    protected string ModId => ModEntry.ModId;
    protected IntegrationManager Integrations => Mod.Integrations;

    protected ModManagerBase(ModEntry mod)
    {
        Mod = mod;
    }

    protected void LogDebuggingInfo(string message)
    {
        if (Config.DebugMode)
            Monitor.Log(message, LogLevel.Info);
    }
    protected void LogDebuggingWarning(string message)
    {
        if (Config.DebugMode)
            Monitor.Log(message, LogLevel.Warn);
    }

}
