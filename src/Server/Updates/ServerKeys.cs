using System.Reflection;
using System.Security.Cryptography;
using Monitorizare.Shared;

namespace Monitorizare.Server.Updates;

/// <summary>Cheia publică de semnare, înglobată ca resursă (<c>agent-signing.pub</c>).</summary>
public static class ServerKeys
{
    public static RSA PublicKey()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("agent-signing.pub")
            ?? throw new InvalidOperationException("Cheia publică înglobată (agent-signing.pub) lipsește.");
        using var reader = new StreamReader(stream);
        return PackageSigning.LoadPublicKeyPem(reader.ReadToEnd());
    }
}
