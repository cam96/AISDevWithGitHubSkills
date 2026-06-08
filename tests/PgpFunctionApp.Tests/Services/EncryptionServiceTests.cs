using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PgpCore;
using PgpFunctionApp.Configuration;
using PgpFunctionApp.Services;
using System.Text;

namespace PgpFunctionApp.Tests.Services;

/// <summary>
/// Unit tests for <see cref="EncryptionService"/>.
/// </summary>
/// <remarks>
/// Crypto-path tests generate a real PGP key pair once per fixture and run
/// full encrypt/decrypt round-trips so we validate that real PGP logic works.
/// Blob-interaction tests use Moq to isolate the service from Azure Storage.
/// </remarks>
[TestFixture]
public class EncryptionServiceTests
{
    // ── Shared PGP key material (generated once for all tests in this fixture) ─
    private static string s_publicKey = null!;
    private static string s_privateKey = null!;
    private const string Passphrase = "test-passphrase-123";

    private Mock<IBlobStorageService> _mockBlobStorageService = null!;
    private IOptions<PgpSettings> _options = null!;
    private Mock<ILogger<EncryptionService>> _mockLogger = null!;
    private EncryptionService _sut = null!;

    [OneTimeSetUp]
    public static async Task OneTimeSetUp()
    {
        // Generate a real PGP key pair once; these are reused across all tests
        // to keep the suite fast without sacrificing real crypto coverage.
        using var publicKeyStream = new MemoryStream();
        using var privateKeyStream = new MemoryStream();
        using var pgp = new PGP();
        await pgp.GenerateKeyAsync(publicKeyStream, privateKeyStream, "test@example.com", Passphrase);
        s_publicKey = Encoding.ASCII.GetString(publicKeyStream.ToArray());
        s_privateKey = Encoding.ASCII.GetString(privateKeyStream.ToArray());
    }

    [SetUp]
    public void SetUp()
    {
        _mockBlobStorageService = new Mock<IBlobStorageService>();
        _mockLogger = new Mock<ILogger<EncryptionService>>();
        _options = Options.Create(new PgpSettings
        {
            Passphrase = Passphrase,
            KeysContainer = "keys",
            PublicKeyBlobName = "public.asc",
            PrivateKeyBlobName = "private.asc",
            EncryptInboxContainer = "encryptinbox",
            EncryptedOutboxContainer = "encryptedoutbox",
            DecryptInboxContainer = "decryptinbox",
            DecryptOutboxContainer = "decryptoutbox"
        });

        _sut = new EncryptionService(_mockBlobStorageService.Object, _options, _mockLogger.Object);
    }

    // ── Constructor ────────────────────────────────────────────────────────────

    [Test]
    public void Constructor_NullBlobStorageService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EncryptionService(null!, _options, _mockLogger.Object));
    }

    [Test]
    public void Constructor_NullOptions_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EncryptionService(_mockBlobStorageService.Object, null!, _mockLogger.Object));
    }

    [Test]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EncryptionService(_mockBlobStorageService.Object, _options, null!));
    }

    // ── EncryptFilesAsync ──────────────────────────────────────────────────────

    [Test]
    public async Task EncryptFilesAsync_NoFilesInInbox_ReturnsZero()
    {
        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "public.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_publicKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("encryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>().AsReadOnly());

        var count = await _sut.EncryptFilesAsync();

        Assert.That(count, Is.EqualTo(0));
    }

    [Test]
    public async Task EncryptFilesAsync_ThreeFilesInInbox_ReturnsThree()
    {
        var plaintext = Encoding.UTF8.GetBytes("Hello, PGP!");

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "public.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_publicKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("encryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "a.txt", "b.txt", "c.txt" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("encryptinbox", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plaintext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("encryptedoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var count = await _sut.EncryptFilesAsync();

        Assert.That(count, Is.EqualTo(3));
    }

    [Test]
    public async Task EncryptFilesAsync_WritesEncryptedBlobWithPgpExtension()
    {
        var plaintext = Encoding.UTF8.GetBytes("Secret data");
        var capturedBlobNames = new List<string>();

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "public.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_publicKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("encryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "report.txt" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("encryptinbox", "report.txt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(plaintext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("encryptedoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, byte[], CancellationToken>((_, name, _, _) => capturedBlobNames.Add(name))
            .Returns(Task.CompletedTask);

        await _sut.EncryptFilesAsync();

        Assert.That(capturedBlobNames, Contains.Item("report.txt.pgp"));
    }

    [Test]
    public async Task EncryptFilesAsync_EncryptedOutputIsValidPgpMessage()
    {
        var plaintext = Encoding.UTF8.GetBytes("Sensitive content");
        byte[]? capturedBytes = null;

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "public.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_publicKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("encryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "data.bin" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("encryptinbox", "data.bin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(plaintext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("encryptedoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, byte[], CancellationToken>((_, _, content, _) => capturedBytes = content)
            .Returns(Task.CompletedTask);

        await _sut.EncryptFilesAsync();

        Assert.That(capturedBytes, Is.Not.Null);
        // ASCII-armored PGP messages start with "-----BEGIN PGP MESSAGE-----"
        var encryptedText = Encoding.ASCII.GetString(capturedBytes!);
        Assert.That(encryptedText, Does.Contain("BEGIN PGP MESSAGE"));
    }

    // ── DecryptFilesAsync ──────────────────────────────────────────────────────

    [Test]
    public async Task DecryptFilesAsync_NoFilesInInbox_ReturnsZero()
    {
        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "private.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_privateKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("decryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>().AsReadOnly());

        var count = await _sut.DecryptFilesAsync();

        Assert.That(count, Is.EqualTo(0));
    }

    [Test]
    public async Task DecryptFilesAsync_EncryptedFile_DecryptsToOriginalContent()
    {
        var originalText = "Round-trip plaintext content";
        var originalBytes = Encoding.UTF8.GetBytes(originalText);

        // Encrypt the plaintext with the real public key so we have a valid ciphertext to decrypt.
        byte[] ciphertext;
        using (var inStream = new MemoryStream(originalBytes))
        using (var outStream = new MemoryStream())
        {
            var encKeys = new EncryptionKeys(s_publicKey);
            using var pgp = new PGP(encKeys);
            await pgp.EncryptAsync(inStream, outStream);
            ciphertext = outStream.ToArray();
        }

        byte[]? decryptedBytes = null;

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "private.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_privateKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("decryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "message.txt.pgp" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("decryptinbox", "message.txt.pgp", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ciphertext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("decryptoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, byte[], CancellationToken>((_, _, content, _) => decryptedBytes = content)
            .Returns(Task.CompletedTask);

        var count = await _sut.DecryptFilesAsync();

        Assert.That(count, Is.EqualTo(1));
        Assert.That(decryptedBytes, Is.Not.Null);
        Assert.That(Encoding.UTF8.GetString(decryptedBytes!), Is.EqualTo(originalText));
    }

    [Test]
    public async Task DecryptFilesAsync_FileWithPgpExtension_StripsExtensionForOutput()
    {
        var originalBytes = Encoding.UTF8.GetBytes("content");
        byte[] ciphertext;
        using (var inStream = new MemoryStream(originalBytes))
        using (var outStream = new MemoryStream())
        {
            var encKeys = new EncryptionKeys(s_publicKey);
            using var pgp = new PGP(encKeys);
            await pgp.EncryptAsync(inStream, outStream);
            ciphertext = outStream.ToArray();
        }

        var capturedBlobNames = new List<string>();

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "private.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_privateKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("decryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "invoice.pdf.pgp" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("decryptinbox", "invoice.pdf.pgp", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ciphertext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("decryptoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, byte[], CancellationToken>((_, name, _, _) => capturedBlobNames.Add(name))
            .Returns(Task.CompletedTask);

        await _sut.DecryptFilesAsync();

        Assert.That(capturedBlobNames, Contains.Item("invoice.pdf"));
    }

    [Test]
    public async Task DecryptFilesAsync_FileWithoutPgpExtension_AppendsDecryptedSuffix()
    {
        var originalBytes = Encoding.UTF8.GetBytes("content");
        byte[] ciphertext;
        using (var inStream = new MemoryStream(originalBytes))
        using (var outStream = new MemoryStream())
        {
            var encKeys = new EncryptionKeys(s_publicKey);
            using var pgp = new PGP(encKeys);
            await pgp.EncryptAsync(inStream, outStream);
            ciphertext = outStream.ToArray();
        }

        var capturedBlobNames = new List<string>();

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "private.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_privateKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("decryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "armoredfile" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("decryptinbox", "armoredfile", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ciphertext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("decryptoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, byte[], CancellationToken>((_, name, _, _) => capturedBlobNames.Add(name))
            .Returns(Task.CompletedTask);

        await _sut.DecryptFilesAsync();

        Assert.That(capturedBlobNames, Contains.Item("armoredfile.decrypted"));
    }

    [Test]
    public async Task DecryptFilesAsync_MultipleFiles_ReturnsCorrectCount()
    {
        var originalBytes = Encoding.UTF8.GetBytes("multi-file test");
        byte[] ciphertext;
        using (var inStream = new MemoryStream(originalBytes))
        using (var outStream = new MemoryStream())
        {
            var encKeys = new EncryptionKeys(s_publicKey);
            using var pgp = new PGP(encKeys);
            await pgp.EncryptAsync(inStream, outStream);
            ciphertext = outStream.ToArray();
        }

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobAsStringAsync("keys", "private.asc", It.IsAny<CancellationToken>()))
            .ReturnsAsync(s_privateKey);

        _mockBlobStorageService
            .Setup(s => s.ListBlobNamesAsync("decryptinbox", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "a.txt.pgp", "b.txt.pgp" }.AsReadOnly());

        _mockBlobStorageService
            .Setup(s => s.DownloadBlobBytesAsync("decryptinbox", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ciphertext);

        _mockBlobStorageService
            .Setup(s => s.UploadBlobAsync("decryptoutbox", It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var count = await _sut.DecryptFilesAsync();

        Assert.That(count, Is.EqualTo(2));
    }
}
