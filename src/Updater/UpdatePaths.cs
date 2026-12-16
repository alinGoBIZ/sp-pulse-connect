namespace Monitorizare.Updater;

/// <summary>Mapare de căi pentru copierea recursivă (robustă față de repetarea rădăcinii ca subșir).</summary>
public static class UpdatePaths
{
    /// <summary>Calea <paramref name="path"/> (aflată sub <paramref name="fromRoot"/>) mutată sub <paramref name="toRoot"/>.</summary>
    public static string MapInto(string fromRoot, string toRoot, string path) =>
        Path.Combine(toRoot, Path.GetRelativePath(fromRoot, path));
}
