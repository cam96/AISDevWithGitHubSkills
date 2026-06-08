namespace PgpFunctionApp.Configuration;

/// <summary>
/// Configuration settings for PGP key management and cryptographic operations.
/// Bind from environment variables using the <c>PgpSettings</c> configuration section.
/// </summary>
/// <example>
/// <code>
/// // local.settings.json
/// "PgpSettings__Passphrase": "my-secret-passphrase",
/// "PgpSettings__Identity": "My App &lt;app@example.com&gt;"
/// </code>
/// </example>
public sealed class PgpSettings
{
    /// <summary>
    /// Gets or sets the passphrase used to protect the PGP private key.
    /// In production, source this from Azure Key Vault via Key Vault References.
    /// </summary>
    public string Passphrase { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the PGP user identity (name/email) embedded in the key ring.
    /// </summary>
    public string Identity { get; set; } = "PGP Function App <pgp@example.com>";

    /// <summary>
    /// Gets or sets the blob container name where PGP keys are stored.
    /// </summary>
    public string KeysContainer { get; set; } = "keys";

    /// <summary>
    /// Gets or sets the blob name for the ASCII-armored public key.
    /// </summary>
    public string PublicKeyBlobName { get; set; } = "public.asc";

    /// <summary>
    /// Gets or sets the blob name for the ASCII-armored private (secret) key ring.
    /// </summary>
    public string PrivateKeyBlobName { get; set; } = "private.asc";

    /// <summary>
    /// Gets or sets the container holding plaintext files to be encrypted.
    /// </summary>
    public string EncryptInboxContainer { get; set; } = "encryptinbox";

    /// <summary>
    /// Gets or sets the container where PGP-encrypted files are written.
    /// </summary>
    public string EncryptedOutboxContainer { get; set; } = "encryptedoutbox";

    /// <summary>
    /// Gets or sets the container holding PGP-encrypted files to be decrypted.
    /// </summary>
    public string DecryptInboxContainer { get; set; } = "decryptinbox";

    /// <summary>
    /// Gets or sets the container where decrypted files are written.
    /// </summary>
    public string DecryptOutboxContainer { get; set; } = "decryptoutbox";
}
