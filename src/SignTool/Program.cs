using System.Text.Json;
using Monitorizare.Shared;

// SignTool: unealtă de build pentru semnarea pachetelor de agent.
//   genkey <dir>                               -> scrie agent-signing.pub + agent-signing.key
//   sign <zip> <privateKeyPem> <version> <out> -> scrie manifestul JSON semnat

if (args.Length == 0)
{
    Console.Error.WriteLine("Utilizare: genkey <dir> | sign <zip> <privateKeyPem> <version> <outManifest>");
    return 2;
}

switch (args[0])
{
    case "genkey" when args.Length == 2:
    {
        var dir = args[1];
        Directory.CreateDirectory(dir);
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        File.WriteAllText(Path.Combine(dir, "agent-signing.pub"), pub);
        File.WriteAllText(Path.Combine(dir, "agent-signing.key"), priv);
        Console.WriteLine($"Chei scrise în {dir} (agent-signing.pub, agent-signing.key).");
        return 0;
    }

    case "sign" when args.Length == 5:
    {
        var (zipPath, keyPath, version, outPath) = (args[1], args[2], args[3], args[4]);
        var zip = File.ReadAllBytes(zipPath);
        using var priv = PackageSigning.LoadPrivateKeyPem(File.ReadAllText(keyPath));
        var manifest = new UpdateManifestDto(version, PackageSigning.Sha256Hex(zip), PackageSigning.Sign(zip, priv));
        File.WriteAllText(outPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Manifest scris: {outPath} (versiune {version}).");
        return 0;
    }

    default:
        Console.Error.WriteLine("Argumente invalide. Utilizare: genkey <dir> | sign <zip> <privateKeyPem> <version> <outManifest>");
        return 2;
}
