using StardewModdingAPI;

namespace PregnancyOddsExpanded.Infrastructure;
// thank you ichortower for this <3
internal static class POEWrapper
{
    public static IMonitor Monitor => ModEntry.SMonitor;
    public static IModHelper ModHelper => ModEntry.SHelper;
}

internal static class Log
{

    public static void Debug(string text) {
        POEWrapper.Monitor.Log(text, LogLevel.Debug);
    }
    public static void Info(string text) {
        POEWrapper.Monitor.Log(text, LogLevel.Info);
    }
    public static void Warn(string text) {
        POEWrapper.Monitor.Log(text, LogLevel.Warn);
    }
    public static void Error(string text) {
        POEWrapper.Monitor.Log(text, LogLevel.Error);
    }
    public static void Trace(string text) {
        POEWrapper.Monitor.Log(text, LogLevel.Trace);
    }

}



internal static class TR
{
    public static string Get(string key)
    {
        return POEWrapper.ModHelper.Translation.Get(key);
    }

    public static string Get(string key, object? tokens)
    {
        return POEWrapper.ModHelper.Translation.Get(key, tokens);
    }
}
