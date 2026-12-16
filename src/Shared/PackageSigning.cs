using System.Security.Cryptography;

namespace Monitorizare.Shared;

/// <summary>
/// Semnare și verificare a pachetelor de agent cu RSA-2048/SHA-256 (PKCS#1).
/// Cheia privată stă pe mașina de build; cheia publică e înglobată în agent și server.
/// </summary>
public static class PackageSigning
{
    /// <summary>SHA-256 al datelor, ca hex cu litere mici (64 de caractere).</summary>
    public static string Sha256Hex(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    /// <summary>Semnează datele (SHA-256, PKCS#1) și întoarce semnătura base64.</summary>
    public static string Sign(byte[] data, RSA priv) =>
        Convert.ToBase64String(priv.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

    /// <summary>Verifică semnătura base64 peste date cu cheia publică.</summary>
    public static bool Verify(byte[] data, string signatureB64, RSA pub)
    {
        try
        {
            return pub.VerifyData(data, Convert.FromBase64String(signatureB64),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (FormatException) { return false; }
    }

    /// <summary>Generează o pereche de chei RSA-2048 în format PEM.</summary>
    public static (string PublicPem, string PrivatePem) GenerateKeyPairPem()
    {
        using var rsa = RSA.Create(2048);
        return (rsa.ExportSubjectPublicKeyInfoPem(), rsa.ExportPkcs8PrivateKeyPem());
    }

    public static RSA LoadPublicKeyPem(string pem)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        return rsa;
    }

    public static RSA LoadPrivateKeyPem(string pem)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        return rsa;
    }
}
