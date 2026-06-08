namespace PgpFunctionApp.Services;

/// <summary>
/// Service for PGP encryption and decryption of files stored in Azure Blob Storage.
/// </summary>
public interface IEncryptionService
{
    /// <summary>
    /// Reads all plaintext files from the encrypt-inbox container, encrypts each with
    /// the stored PGP public key, and writes the resulting <c>.pgp</c> files to the
    /// encrypted-outbox container.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The number of files successfully encrypted.</returns>
    Task<int> EncryptFilesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads all PGP-encrypted files from the decrypt-inbox container, decrypts each
    /// using the stored PGP private key, and writes the plaintext files to the
    /// decrypt-outbox container.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The number of files successfully decrypted.</returns>
    Task<int> DecryptFilesAsync(CancellationToken cancellationToken = default);
}
