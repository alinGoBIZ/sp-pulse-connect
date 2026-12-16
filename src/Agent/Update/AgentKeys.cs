using System.Reflection;
using System.Security.Cryptography;
using Monitorizare.Shared;

namespace Monitorizare.Agent.Update;

/// <summary>Cheia publică de semnare, înglobată în agent ca resursă (<c>agent-signing.pub</c>).</summary>
public static class AgentKeys
{
    public static RSA PublicKey()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("agent-signing.pub")
            ?? throw new InvalidOperationException("Cheia publică înglobată (agent-signing.pub) lipsește.");
        using var reader = new StreamReader(stream);
        return PackageSigning.LoadPublicKeyPem(reader.ReadToEnd());
    }
}
