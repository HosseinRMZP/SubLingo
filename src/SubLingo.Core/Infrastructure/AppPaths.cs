namespace SubLingo.Infrastructure;

public sealed class AppPaths
{
    public AppPaths(string? rootOverride = null)
    {
        Root = rootOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SubLingo");
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(LogsDirectory);
    }

    public string Root { get; }
    public string DatabasePath => Path.Combine(Root, "sublingo.db");
    public string LogsDirectory => Path.Combine(Root, "logs");
}
