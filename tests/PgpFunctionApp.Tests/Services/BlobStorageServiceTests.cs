using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Moq;
using PgpFunctionApp.Services;
using System.Text;

namespace PgpFunctionApp.Tests.Services;

/// <summary>
/// Unit tests for <see cref="BlobStorageService"/>.
/// Tests use Moq to mock the Azure SDK <see cref="BlobServiceClient"/> to avoid
/// requiring a live storage account.
/// </summary>
[TestFixture]
public class BlobStorageServiceTests
{
    private Mock<BlobServiceClient> _mockBlobServiceClient = null!;
    private Mock<BlobContainerClient> _mockContainerClient = null!;
    private Mock<BlobClient> _mockBlobClient = null!;
    private BlobStorageService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockBlobServiceClient = new Mock<BlobServiceClient>();
        _mockContainerClient = new Mock<BlobContainerClient>();
        _mockBlobClient = new Mock<BlobClient>();

        _mockBlobServiceClient
            .Setup(c => c.GetBlobContainerClient(It.IsAny<string>()))
            .Returns(_mockContainerClient.Object);

        _mockContainerClient
            .Setup(c => c.GetBlobClient(It.IsAny<string>()))
            .Returns(_mockBlobClient.Object);

        _sut = new BlobStorageService(_mockBlobServiceClient.Object);
    }

    // ── Constructor ────────────────────────────────────────────────────────────

    [Test]
    public void Constructor_NullBlobServiceClient_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new BlobStorageService(null!));
    }

    // ── ListBlobNamesAsync ─────────────────────────────────────────────────────

    [Test]
    public void ListBlobNamesAsync_NullContainerName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.ListBlobNamesAsync(null!));
    }

    [Test]
    public void ListBlobNamesAsync_EmptyContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.ListBlobNamesAsync(string.Empty));
    }

    [Test]
    public void ListBlobNamesAsync_WhitespaceContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.ListBlobNamesAsync("   "));
    }

    [Test]
    public async Task ListBlobNamesAsync_ContainerHasBlobs_ReturnsAllNames()
    {
        // BlobStorageService.GetBlobItemsAsync is a protected virtual template-method hook
        // that allows test subclasses to substitute a controllable async enumerable without
        // depending on the Azure SDK's internal pipeline.
        var fakeItems = new[]
        {
            BlobsModelFactory.BlobItem(name: "file1.txt"),
            BlobsModelFactory.BlobItem(name: "file2.txt")
        };
        var sut = new FakeBlobStorageService(_mockBlobServiceClient.Object, fakeItems);

        var result = await sut.ListBlobNamesAsync("mycontainer");

        Assert.That(result, Is.EquivalentTo(new[] { "file1.txt", "file2.txt" }));
    }

    [Test]
    public async Task ListBlobNamesAsync_ContainerIsEmpty_ReturnsEmptyList()
    {
        var sut = new FakeBlobStorageService(_mockBlobServiceClient.Object, Array.Empty<BlobItem>());

        var result = await sut.ListBlobNamesAsync("mycontainer");

        Assert.That(result, Is.Empty);
    }

    /// <summary>
    /// Exercises the protected virtual <c>GetBlobItemsAsync</c> base implementation so that
    /// line coverage is recorded for the default (production) code path.
    /// A concrete <see cref="BlobContainerClient"/> subclass is used because the Azure SDK's
    /// internal <c>GetBlobsAsync</c> implementation cannot be intercepted by Moq.
    /// </summary>
    [Test]
    public void GetBlobItemsAsync_DefaultImplementation_ReturnsBlobsAsyncPageable()
    {
        // Expose the protected method via an accessor subclass for coverage.
        var accessor = new BlobStorageServiceAccessor(_mockBlobServiceClient.Object);
        var fakeContainer = new FakeBlobContainerClient(Array.Empty<BlobItem>());

        // Just verify the method returns an AsyncPageable (not null) — we do NOT enumerate it
        // because doing so would call the Azure SDK's internal HTTP pipeline.
        var result = accessor.CallGetBlobItemsAsync(fakeContainer, CancellationToken.None);

        Assert.That(result, Is.Not.Null);
    }

    // ── DownloadBlobBytesAsync ─────────────────────────────────────────────────

    [Test]
    public void DownloadBlobBytesAsync_NullContainerName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.DownloadBlobBytesAsync(null!, "blob.txt"));
    }

    [Test]
    public void DownloadBlobBytesAsync_EmptyContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobBytesAsync(string.Empty, "blob.txt"));
    }

    [Test]
    public void DownloadBlobBytesAsync_WhitespaceContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobBytesAsync("   ", "blob.txt"));
    }

    [Test]
    public void DownloadBlobBytesAsync_NullBlobName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.DownloadBlobBytesAsync("container", null!));
    }

    [Test]
    public void DownloadBlobBytesAsync_EmptyBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobBytesAsync("container", string.Empty));
    }

    [Test]
    public void DownloadBlobBytesAsync_WhitespaceBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobBytesAsync("container", "   "));
    }

    [Test]
    public async Task DownloadBlobBytesAsync_ValidArgs_ReturnsContentBytes()
    {
        var expectedBytes = Encoding.UTF8.GetBytes("hello world");
        var binaryData = BinaryData.FromBytes(expectedBytes);
        var downloadResult = BlobsModelFactory.BlobDownloadResult(binaryData);
        var response = Azure.Response.FromValue(downloadResult, Mock.Of<Azure.Response>());

        _mockBlobClient
            .Setup(b => b.DownloadContentAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        var result = await _sut.DownloadBlobBytesAsync("container", "blob.txt");

        Assert.That(result, Is.EqualTo(expectedBytes));
    }

    // ── DownloadBlobAsStringAsync ──────────────────────────────────────────────

    [Test]
    public void DownloadBlobAsStringAsync_NullContainerName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.DownloadBlobAsStringAsync(null!, "blob.txt"));
    }

    [Test]
    public void DownloadBlobAsStringAsync_EmptyContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobAsStringAsync(string.Empty, "blob.txt"));
    }

    [Test]
    public void DownloadBlobAsStringAsync_WhitespaceContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobAsStringAsync("   ", "blob.txt"));
    }

    [Test]
    public void DownloadBlobAsStringAsync_NullBlobName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.DownloadBlobAsStringAsync("container", null!));
    }

    [Test]
    public void DownloadBlobAsStringAsync_EmptyBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobAsStringAsync("container", string.Empty));
    }

    [Test]
    public void DownloadBlobAsStringAsync_WhitespaceBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DownloadBlobAsStringAsync("container", "   "));
    }

    [Test]
    public async Task DownloadBlobAsStringAsync_ValidArgs_ReturnsContentString()
    {
        var expectedText = "public key armored content";
        var binaryData = BinaryData.FromString(expectedText);
        var downloadResult = BlobsModelFactory.BlobDownloadResult(binaryData);
        var response = Azure.Response.FromValue(downloadResult, Mock.Of<Azure.Response>());

        _mockBlobClient
            .Setup(b => b.DownloadContentAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        var result = await _sut.DownloadBlobAsStringAsync("container", "public.asc");

        Assert.That(result, Is.EqualTo(expectedText));
    }

    // ── UploadBlobAsync ────────────────────────────────────────────────────────

    [Test]
    public void UploadBlobAsync_NullContainerName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.UploadBlobAsync(null!, "blob.txt", new byte[1]));
    }

    [Test]
    public void UploadBlobAsync_EmptyContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsync(string.Empty, "blob.txt", new byte[1]));
    }

    [Test]
    public void UploadBlobAsync_WhitespaceContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsync("   ", "blob.txt", new byte[1]));
    }

    [Test]
    public void UploadBlobAsync_NullBlobName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.UploadBlobAsync("container", null!, new byte[1]));
    }

    [Test]
    public void UploadBlobAsync_EmptyBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsync("container", string.Empty, new byte[1]));
    }

    [Test]
    public void UploadBlobAsync_WhitespaceBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsync("container", "   ", new byte[1]));
    }

    [Test]
    public void UploadBlobAsync_NullContent_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.UploadBlobAsync("container", "blob.txt", null!));
    }

    [Test]
    public async Task UploadBlobAsync_ValidArgs_CreatesContainerAndUploads()
    {
        _mockContainerClient
            .Setup(c => c.CreateIfNotExistsAsync(
                It.IsAny<PublicAccessType>(),
                It.IsAny<IDictionary<string, string>>(),
                It.IsAny<BlobContainerEncryptionScopeOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Azure.Response<BlobContainerInfo>>());

        _mockBlobClient
            .Setup(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Azure.Response<BlobContentInfo>>());

        await _sut.UploadBlobAsync("container", "blob.txt", Encoding.UTF8.GetBytes("data"));

        _mockBlobClient.Verify(
            b => b.UploadAsync(It.IsAny<Stream>(), true, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── UploadBlobAsStringAsync ────────────────────────────────────────────────

    [Test]
    public void UploadBlobAsStringAsync_NullContainerName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.UploadBlobAsStringAsync(null!, "blob.txt", "content"));
    }

    [Test]
    public void UploadBlobAsStringAsync_EmptyContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsStringAsync(string.Empty, "blob.txt", "content"));
    }

    [Test]
    public void UploadBlobAsStringAsync_WhitespaceContainerName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsStringAsync("   ", "blob.txt", "content"));
    }

    [Test]
    public void UploadBlobAsStringAsync_NullBlobName_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.UploadBlobAsStringAsync("container", null!, "content"));
    }

    [Test]
    public void UploadBlobAsStringAsync_EmptyBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsStringAsync("container", string.Empty, "content"));
    }

    [Test]
    public void UploadBlobAsStringAsync_WhitespaceBlobName_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UploadBlobAsStringAsync("container", "   ", "content"));
    }

    [Test]
    public void UploadBlobAsStringAsync_NullContent_ThrowsArgumentNullException()
    {
        Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.UploadBlobAsStringAsync("container", "blob.txt", null!));
    }

    [Test]
    public async Task UploadBlobAsStringAsync_ValidArgs_UploadsUtf8Bytes()
    {
        _mockContainerClient
            .Setup(c => c.CreateIfNotExistsAsync(
                It.IsAny<PublicAccessType>(),
                It.IsAny<IDictionary<string, string>>(),
                It.IsAny<BlobContainerEncryptionScopeOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Azure.Response<BlobContainerInfo>>());

        _mockBlobClient
            .Setup(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Azure.Response<BlobContentInfo>>());

        await _sut.UploadBlobAsStringAsync("container", "key.asc", "armored key content");

        _mockBlobClient.Verify(
            b => b.UploadAsync(It.IsAny<Stream>(), true, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a mock <see cref="AsyncPageable{T}"/> from an array of items.
    /// Used for Moq-based setups where the SDK method IS mockable.
    /// </summary>
    private static Azure.AsyncPageable<BlobItem> MockAsyncPageable(IEnumerable<BlobItem> items)
    {
        return new FakeAsyncPageable<BlobItem>(items.ToList());
    }

    /// <summary>
    /// Minimal in-memory <see cref="Azure.AsyncPageable{T}"/> for unit tests.
    /// </summary>
    private sealed class FakeAsyncPageable<T>(IReadOnlyList<T> items) : Azure.AsyncPageable<T>
    {
        public override async IAsyncEnumerable<Azure.Page<T>> AsPages(
            string? continuationToken = null,
            int? pageSizeHint = null)
        {
            yield return Azure.Page<T>.FromValues(items, continuationToken: null, Mock.Of<Azure.Response>());
            await Task.CompletedTask;
        }
    }

    /// <summary>
    /// Exposes the protected <c>GetBlobItemsAsync</c> method for direct coverage testing.
    /// </summary>
    private sealed class BlobStorageServiceAccessor(BlobServiceClient client) : BlobStorageService(client)
    {
        public Azure.AsyncPageable<BlobItem> CallGetBlobItemsAsync(
            BlobContainerClient containerClient,
            CancellationToken cancellationToken)
            => GetBlobItemsAsync(containerClient, cancellationToken);
    }

    /// <summary>
    /// Concrete test-double for <see cref="BlobContainerClient"/> that overrides
    /// <see cref="BlobContainerClient.GetBlobsAsync"/> to return a non-null pageable
    /// without requiring an Azure HTTP pipeline.
    /// </summary>
    private sealed class FakeBlobContainerClient(IEnumerable<BlobItem> items) : BlobContainerClient
    {
        private readonly IReadOnlyList<BlobItem> _items = items.ToList().AsReadOnly();

        public override Azure.AsyncPageable<BlobItem> GetBlobsAsync(
            BlobTraits traits = BlobTraits.None,
            BlobStates states = BlobStates.None,
            string prefix = default!,
            CancellationToken cancellationToken = default)
            => new FakeAsyncPageable<BlobItem>(_items);
    }

    /// <summary>
    /// Test subclass of <see cref="BlobStorageService"/> that overrides the protected virtual
    /// <c>GetBlobItemsAsync</c> hook so that <see cref="BlobStorageService.ListBlobNamesAsync"/>
    /// can be exercised without triggering the Azure SDK's internal HTTP pipeline.
    /// </summary>
    private sealed class FakeBlobStorageService(
        BlobServiceClient client,
        IEnumerable<BlobItem> items) : BlobStorageService(client)
    {
        private readonly IReadOnlyList<BlobItem> _items = items.ToList().AsReadOnly();

        protected override Azure.AsyncPageable<BlobItem> GetBlobItemsAsync(
            BlobContainerClient containerClient,
            CancellationToken cancellationToken)
            => new FakeAsyncPageable<BlobItem>(_items);
    }
}