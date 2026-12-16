namespace Monitorizare.Updater;

/// <summary>Decizia de rollback a actualizării (logică pură, testabilă).</summary>
public static class UpdatePlan
{
    /// <summary>Se revine la versiunea veche dacă noul agent nu a semnalat pornirea reușită până la expirarea timpului.</summary>
    public static bool ShouldRollback(bool startedOkSeen, TimeSpan waited, TimeSpan timeout) =>
        !startedOkSeen && waited >= timeout;
}
