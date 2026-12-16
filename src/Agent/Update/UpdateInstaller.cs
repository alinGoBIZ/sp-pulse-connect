using System.Security.Cryptography;
using Monitorizare.Shared;

namespace Monitorizare.Agent.Update;

/// <summary>Verifică integritatea unui pachet descărcat înainte de aplicare.</summary>
public class UpdateInstaller
{
    /// <summary>Pachetul e acceptat doar dacă semnătura e validă ȘI hash-ul SHA-256 corespunde manifestului.</summary>
    public bool TryVerify(byte[] zip, UpdateManifestDto m, RSA pub)
    {
        if (!string.Equals(PackageSigning.Sha256Hex(zip), m.Sha256, StringComparison.OrdinalIgnoreCase))
            return false;
        return PackageSigning.Verify(zip, m.SignatureB64, pub);
    }
}
