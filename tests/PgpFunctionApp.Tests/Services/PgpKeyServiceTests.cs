using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PgpCore;
using PgpFunctionApp.Configuration;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Tests.Services;

/// <summary>
/// Unit tests for <see cref="PgpKeyService"/>.
/// These tests use mocked blob storage to verify correct upload behavior, and
/// integration-style assertions to confirm that real PGP keys are generated.
/// </summary>
[TestFixture]
public class PgpKeyServiceTests
{
    private Mock<IBlobStorageService> _mockBlobStorageService = null!;
    private IOptions<PgpSettings> _options = null!;
    private PgpKeyService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockBlobStorageService = new Mock<IBlobStorageService>();
        _options = Options.Create(new PgpSettings
        {
            Passphrase = "test-passphrase",
            Identity = "Test User <test@example.com>",
            KeysContainer = "keys",
            PublicKeyBlobName = "public.asc",
            PrivateKeyBlobName = "private.asc"
        });

        _sut = new PgpKeyService(_mockBlobStorageService.Object, _options);
    }

    // ── Constructor ────────────────────────────────────────────────────────────

    [Test]
    public void Constructor_NullBlobStorageService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PgpKeyService(null!, _options));
    }

    [Test]
    public void Constructor_NullOptions_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PgpKeyService(_mockBlobStorageService.Object, null!));
    }

    // ── GenerateAndStoreKeyPairAsync ───────────────────────────────────────────

    [Test]
    public async Task GenerateAndStoreKeyPairAsync_UploadsPublicKeyToCorrectContainer()
    {
        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.GenerateAndStoreKeyPairAsync();

        _mockBlobStorageService.Verify(
            s => s.UploadBlobAsStringAsync(
                "keys", "public.asc", It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task GenerateAndStoreKeyPairAsync_UploadsPrivateKeyToCorrectContainer()
    {
        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.GenerateAndStoreKeyPairAsync();

        _mockBlobStorageService.Verify(
            s => s.UploadBlobAsStringAsync(
                "keys", "private.asc", It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task GenerateAndStoreKeyPairAsync_PublicKeyContentIsArmoredPgp()
    {
        string? capturedPublicKey = null;

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync("keys", "public.asc", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string, CancellationToken>((_, _, content, _) => capturedPublicKey = content)
            .Returns(Task.CompletedTask);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync("keys", "private.asc", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.GenerateAndStoreKeyPairAsync();

        Assert.That(capturedPublicKey, Is.Not.Null);
        Assert.That(capturedPublicKey, Does.Contain("BEGIN PGP PUBLIC KEY BLOCK"));
    }

    [Test]
    public async Task GenerateAndStoreKeyPairAsync_PrivateKeyContentIsArmoredPgp()
    {
        string? capturedPrivateKey = null;

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync("keys", "public.asc", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync("keys", "private.asc", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string, CancellationToken>((_, _, content, _) => capturedPrivateKey = content)
            .Returns(Task.CompletedTask);

        await _sut.GenerateAndStoreKeyPairAsync();

        Assert.That(capturedPrivateKey, Is.Not.Null);
        Assert.That(capturedPrivateKey, Does.Contain("BEGIN PGP PRIVATE KEY BLOCK"));
    }

    [Test]
    public async Task GenerateAndStoreKeyPairAsync_RespectsCancellationToken()
    {
        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsStringAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        using var cts = new CancellationTokenSource();
        await _sut.GenerateAndStoreKeyPairAsync(cts.Token);

        _mockBlobStorageService.Verify(
            s => s.UploadBlobAsStringAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                cts.Token),
            Times.Exactly(2));
    }
}
