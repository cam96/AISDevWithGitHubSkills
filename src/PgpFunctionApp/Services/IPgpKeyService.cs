namespace PgpFunctionApp.Services;

/// <summary>
/// Service for generating PGP key pairs and persisting them to blob storage.
/// </summary>
public interface IPgpKeyService
{
    /// <summary>
    /// Generates a new RSA-4096 PGP key pair (ASCII-armored) and stores the public
    /// and private keys in the configured blob container.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task GenerateAndStoreKeyPairAsync(CancellationToken cancellationToken = default);
}
