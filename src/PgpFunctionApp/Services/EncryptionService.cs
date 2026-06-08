using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PgpCore;
using PgpFunctionApp.Configuration;

namespace PgpFunctionApp.Services;

/// <summary>
/// PGP file encryption/decryption service backed by PgpCore.
/// Reads keys from blob storage, processes files from inbox containers, and
/// writes results to outbox containers.
/// </summary>
public sealed class EncryptionService : IEncryptionService
{
    private readonly IBlobStorageService _blobStorageService;
    private readonly PgpSettings _settings;
    private readonly ILogger<EncryptionService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="EncryptionService"/>.
    /// </summary>
    /// <param name="blobStorageService">The blob storage service.</param>
    /// <param name="settings">The PGP configuration settings.</param>
    /// <param name="logger">The logger.</param>
    public EncryptionService(
        IBlobStorageService blobStorageService,
        IOptions<PgpSettings> settings,
        ILogger<EncryptionService> logger)
    {
        ArgumentNullException.ThrowIfNull(blobStorageService);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(logger);

        _blobStorageService = blobStorageService;
        _settings = settings.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<int> EncryptFilesAsync(CancellationToken cancellationToken = default)
    {
        // Load the ASCII-armored public key from blob storage.
        var publicKeyArmored = await _blobStorageService.DownloadBlobAsStringAsync(
            _settings.KeysContainer,
            _settings.PublicKeyBlobName,
            cancellationToken);

        var blobNames = await _blobStorageService.ListBlobNamesAsync(
            _settings.EncryptInboxContainer,
            cancellationToken);

        var processedCount = 0;

        // EncryptionKeys wraps the public key; reuse it for all files in the batch.
        var encryptionKeys = new EncryptionKeys(publicKeyArmored);
        using var pgp = new PGP(encryptionKeys);

        foreach (var blobName in blobNames)
        {
            _logger.LogInformation("Encrypting file: {BlobName}", blobName);

            var plainBytes = await _blobStorageService.DownloadBlobBytesAsync(
                _settings.EncryptInboxContainer,
                blobName,
                cancellationToken);

            using var inputStream = new MemoryStream(plainBytes);
            using var outputStream = new MemoryStream();

            // PgpCore encrypts with AES-256 + integrity packet and ASCII-armors the output.
            await pgp.EncryptAsync(inputStream, outputStream);

            var outputBlobName = blobName + ".pgp";
            await _blobStorageService.UploadBlobAsync(
                _settings.EncryptedOutboxContainer,
                outputBlobName,
                outputStream.ToArray(),
                cancellationToken);

            processedCount++;
            _logger.LogInformation("Encrypted {BlobName} -> {OutputBlobName}", blobName, outputBlobName);
        }

        return processedCount;
    }

    /// <inheritdoc />
    public async Task<int> DecryptFilesAsync(CancellationToken cancellationToken = default)
    {
        // Load the ASCII-armored private key and passphrase from blob storage / settings.
        var privateKeyArmored = await _blobStorageService.DownloadBlobAsStringAsync(
            _settings.KeysContainer,
            _settings.PrivateKeyBlobName,
            cancellationToken);

        var blobNames = await _blobStorageService.ListBlobNamesAsync(
            _settings.DecryptInboxContainer,
            cancellationToken);

        var processedCount = 0;

        // EncryptionKeys wraps the private key + passphrase; reuse for all files in the batch.
        var encryptionKeys = new EncryptionKeys(privateKeyArmored, _settings.Passphrase);
        using var pgp = new PGP(encryptionKeys);

        foreach (var blobName in blobNames)
        {
            _logger.LogInformation("Decrypting file: {BlobName}", blobName);

            var encryptedBytes = await _blobStorageService.DownloadBlobBytesAsync(
                _settings.DecryptInboxContainer,
                blobName,
                cancellationToken);

            using var inputStream = new MemoryStream(encryptedBytes);
            using var outputStream = new MemoryStream();

            await pgp.DecryptAsync(inputStream, outputStream);

            // Strip the .pgp extension for the output filename if present.
            var outputBlobName = blobName.EndsWith(".pgp", StringComparison.OrdinalIgnoreCase)
                ? blobName[..^4]
                : blobName + ".decrypted";

            await _blobStorageService.UploadBlobAsync(
                _settings.DecryptOutboxContainer,
                outputBlobName,
                outputStream.ToArray(),
                cancellationToken);

            processedCount++;
            _logger.LogInformation("Decrypted {BlobName} -> {OutputBlobName}", blobName, outputBlobName);
        }

        return processedCount;
    }
}
