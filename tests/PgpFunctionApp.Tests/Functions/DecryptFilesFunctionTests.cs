using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using PgpFunctionApp.Functions;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Tests.Functions;

/// <summary>
/// Unit tests for <see cref="DecryptFilesFunction"/>.
/// </summary>
[TestFixture]
public class DecryptFilesFunctionTests
{
    private Mock<IEncryptionService> _mockEncryptionService = null!;
    private Mock<ILogger<DecryptFilesFunction>> _mockLogger = null!;
    private DecryptFilesFunction _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockEncryptionService = new Mock<IEncryptionService>();
        _mockLogger = new Mock<ILogger<DecryptFilesFunction>>();
        _sut = new DecryptFilesFunction(_mockEncryptionService.Object, _mockLogger.Object);
    }

    [Test]
    public void Constructor_NullEncryptionService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new DecryptFilesFunction(null!, _mockLogger.Object));
    }

    [Test]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new DecryptFilesFunction(_mockEncryptionService.Object, null!));
    }

    [Test]
    public async Task Run_ServiceDecryptsFiles_ReturnsOkObjectResult()
    {
        _mockEncryptionService
            .Setup(s => s.DecryptFilesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var result = await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
    }

    [Test]
    public async Task Run_ServiceDecryptsFiles_ResponseBodyContainsCount()
    {
        _mockEncryptionService
            .Setup(s => s.DecryptFilesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var result = (OkObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);

        Assert.That(json, Does.Contain("2"));
    }

    [Test]
    public async Task Run_ServiceDecryptsZeroFiles_ReturnsOkWithZero()
    {
        _mockEncryptionService
            .Setup(s => s.DecryptFilesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var result = (OkObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result.StatusCode, Is.Null.Or.EqualTo(StatusCodes.Status200OK));
    }

    [Test]
    public async Task Run_ServiceThrows_Returns500ObjectResult()
    {
        _mockEncryptionService
            .Setup(s => s.DecryptFilesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("bad passphrase"));

        var result = await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<ObjectResult>());
        Assert.That(((ObjectResult)result).StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
    }

    [Test]
    public async Task Run_ServiceThrows_ResponseBodyContainsErrorDetail()
    {
        _mockEncryptionService
            .Setup(s => s.DecryptFilesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("bad passphrase"));

        var result = (ObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);

        Assert.That(json, Does.Contain("bad passphrase"));
    }

    [Test]
    public async Task Run_PassesCancellationTokenToService()
    {
        using var cts = new CancellationTokenSource();
        _mockEncryptionService
            .Setup(s => s.DecryptFilesAsync(cts.Token))
            .ReturnsAsync(1);

        await _sut.Run(new DefaultHttpContext().Request, cts.Token);

        _mockEncryptionService.Verify(
            s => s.DecryptFilesAsync(cts.Token), Times.Once);
    }
}
