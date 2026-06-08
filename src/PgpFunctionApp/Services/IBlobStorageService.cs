namespace PgpFunctionApp.Services;

/// <summary>
/// Abstraction over Azure Blob Storage operations.
/// Enables unit testing by decoupling callers from the Azure SDK.
/// </summary>
public interface IBlobStorageService
{
    /// <summary>
    /// Returns the names of all blobs in the specified container.
    /// </summary>
    /// <param name="containerName">The name of the blob container.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A read-only list of blob names.</returns>
    Task<IReadOnlyList<string>> ListBlobNamesAsync(
        string containerName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the content of a blob as a byte array.
    /// </summary>
    /// <param name="containerName">The name of the blob container.</param>
    /// <param name="blobName">The name of the blob.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The blob content as bytes.</returns>
    Task<byte[]> DownloadBlobBytesAsync(
        string containerName,
        string blobName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the content of a blob as a UTF-8 string.
    /// </summary>
    /// <param name="containerName">The name of the blob container.</param>
    /// <param name="blobName">The name of the blob.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The blob content as a string.</returns>
    Task<string> DownloadBlobAsStringAsync(
        string containerName,
        string blobName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads byte content to a blob, creating the container if it does not exist.
    /// Overwrites any existing blob with the same name.
    /// </summary>
    /// <param name="containerName">The name of the blob container.</param>
    /// <param name="blobName">The name of the blob.</param>
    /// <param name="content">The content to upload.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task UploadBlobAsync(
        string containerName,
        string blobName,
        byte[] content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads a UTF-8 string to a blob, creating the container if it does not exist.
    /// Overwrites any existing blob with the same name.
    /// </summary>
    /// <param name="containerName">The name of the blob container.</param>
    /// <param name="blobName">The name of the blob.</param>
    /// <param name="content">The string content to upload.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task UploadBlobAsStringAsync(
        string containerName,
        string blobName,
        string content,
        CancellationToken cancellationToken = default);
}
