using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using System.Text;

namespace PgpFunctionApp.Services;

/// <summary>
/// Azure Blob Storage service implementation backed by <see cref="BlobServiceClient"/>.
/// In Azure, the client is configured with managed identity.
/// In local development, it uses the Azurite emulator via a connection string.
/// </summary>
public class BlobStorageService : IBlobStorageService
{
    private readonly BlobServiceClient _blobServiceClient;

    /// <summary>
    /// Initializes a new instance of <see cref="BlobStorageService"/>.
    /// </summary>
    /// <param name="blobServiceClient">The Azure Blob Storage client.</param>
    public BlobStorageService(BlobServiceClient blobServiceClient)
    {
        ArgumentNullException.ThrowIfNull(blobServiceClient);
        _blobServiceClient = blobServiceClient;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListBlobNamesAsync(
        string containerName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerName);

        var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
        var names = new List<string>();

        await foreach (var item in GetBlobItemsAsync(containerClient, cancellationToken))
        {
            names.Add(item.Name);
        }

        return names.AsReadOnly();
    }

    /// <summary>
    /// Returns an async sequence of <see cref="BlobItem"/> from the given container client.
    /// Protected virtual to allow test subclasses to substitute a controllable enumerable
    /// without depending on the Azure SDK's internal pipeline.
    /// </summary>
    /// <param name="containerClient">The container client to enumerate.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>An <see cref="Azure.AsyncPageable{T}"/> of blob items.</returns>
    protected virtual Azure.AsyncPageable<BlobItem> GetBlobItemsAsync(
        BlobContainerClient containerClient,
        CancellationToken cancellationToken)
        => containerClient.GetBlobsAsync(cancellationToken: cancellationToken);

    /// <inheritdoc />
    public async Task<byte[]> DownloadBlobBytesAsync(
        string containerName,
        string blobName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);

        var blobClient = _blobServiceClient
            .GetBlobContainerClient(containerName)
            .GetBlobClient(blobName);

        var response = await blobClient.DownloadContentAsync(cancellationToken);

        return response.Value.Content.ToArray();
    }

    /// <inheritdoc />
    public async Task<string> DownloadBlobAsStringAsync(
        string containerName,
        string blobName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);

        var blobClient = _blobServiceClient
            .GetBlobContainerClient(containerName)
            .GetBlobClient(blobName);

        var response = await blobClient.DownloadContentAsync(cancellationToken);

        return response.Value.Content.ToString();
    }

    /// <inheritdoc />
    public async Task UploadBlobAsync(
        string containerName,
        string blobName,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);
        ArgumentNullException.ThrowIfNull(content);

        var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);

        // Create the container if it does not exist so callers do not need to pre-provision it.
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobClient = containerClient.GetBlobClient(blobName);
        using var stream = new MemoryStream(content);
        await blobClient.UploadAsync(stream, overwrite: true, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public async Task UploadBlobAsStringAsync(
        string containerName,
        string blobName,
        string content,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);
        ArgumentNullException.ThrowIfNull(content);

        var bytes = Encoding.UTF8.GetBytes(content);
        await UploadBlobAsync(containerName, blobName, bytes, cancellationToken);
    }
}
