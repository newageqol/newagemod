using BepInEx;
using BepInEx.Logging;
using NewAgeShared;

namespace NewAge2D;

internal static class Journal
{
    private const long Limit = 5_000_000;

    private static Tape _tape;

    public static string Path => System.IO.Path.Combine(Paths.CachePath, "NewAge2D", "plugin.log");

    public static void Attach(ManualLogSource source)
    {
        try
        {
            string home = System.IO.Path.GetDirectoryName(Path);
            Directory.CreateDirectory(home);
            foreach (string stale in new[] { "trace.log", "trace.prev.log" })
            {
                try
                {
                    string path = System.IO.Path.Combine(home, stale);
                    if (File.Exists(path)) File.Delete(path);
                }
                catch { }
            }
            _tape = new Tape(Path, Path + ".old", Limit, $"===== start {DateTime.Now:yyyy-MM-dd HH:mm:ss} =====", why => source.LogWarning("[journal] " + why));
            source.LogEvent += OnLog;
        }
        catch (Exception ex)
        {
            source.LogWarning("log did not open: " + ex.Message);
        }
    }

    public static void Detach(ManualLogSource source)
    {
        source.LogEvent -= OnLog;
        _tape?.Dispose();
        _tape = null;
    }

    private static void OnLog(object sender, LogEventArgs e) => _tape?.Add(e.Level, e.Data as string ?? e.Data?.ToString());
}
