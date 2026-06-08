using Microsoft.Extensions.Options;
using PgpCore;
using PgpFunctionApp.Configuration;

namespace PgpFunctionApp.Services;

/// <summary>
/// PGP key generation service powered by PgpCore.
/// Generates an RSA-4096 key pair (ASCII-armored) and stores the public and
/// private keys in the configured Azure Blob Storage container.
/// </summary>
public sealed class PgpKeyService : IPgpKeyService
{
    private readonly IBlobStorageService _blobStorageService;
    private readonly PgpSettings _settings;

    /// <summary>
    /// Initializes a new instance of <see cref="PgpKeyService"/>.
    /// </summary>
    /// <param name="blobStorageService">The blob storage service for key persistence.</param>
    /// <param name="settings">The PGP configuration settings.</param>
    public PgpKeyService(IBlobStorageService blobStorageService, IOptions<PgpSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(blobStorageService);
        ArgumentNullException.ThrowIfNull(settings);

        _blobStorageService = blobStorageService;
        _settings = settings.Value;
    }

    /// <inheritdoc />
    public async Task GenerateAndStoreKeyPairAsync(CancellationToken cancellationToken = default)
    {
        using var publicKeyStream = new MemoryStream();
        using var privateKeyStream = new MemoryStream();

        // PgpCore generates an RSA-4096 key pair and writes both keys as ASCII-armored streams.
        // The private key ring is protected with AES-256 using the supplied passphrase.
        using var pgp = new PGP();
        await pgp.GenerateKeyAsync(
            publicKeyStream,
            privateKeyStream,
            _settings.Identity,
            _settings.Passphrase);

        var publicKeyArmored = System.Text.Encoding.ASCII.GetString(publicKeyStream.ToArray());
        var privateKeyArmored = System.Text.Encoding.ASCII.GetString(privateKeyStream.ToArray());

        // Persist both keys to blob storage concurrently for efficiency.
        await Task.WhenAll(
            _blobStorageService.UploadBlobAsStringAsync(
                _settings.KeysContainer,
                _settings.PublicKeyBlobName,
                publicKeyArmored,
                cancellationToken),
            _blobStorageService.UploadBlobAsStringAsync(
                _settings.KeysContainer,
                _settings.PrivateKeyBlobName,
                privateKeyArmored,
                cancellationToken));
    }
}
