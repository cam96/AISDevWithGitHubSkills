using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using PgpFunctionApp.Functions;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Tests.Functions;

/// <summary>
/// Unit tests for <see cref="EncryptFilesFunction"/>.
/// </summary>
[TestFixture]
public class EncryptFilesFunctionTests
{
    private Mock<IEncryptionService> _mockEncryptionService = null!;
    private Mock<ILogger<EncryptFilesFunction>> _mockLogger = null!;
    private EncryptFilesFunction _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockEncryptionService = new Mock<IEncryptionService>();
        _mockLogger = new Mock<ILogger<EncryptFilesFunction>>();
        _sut = new EncryptFilesFunction(_mockEncryptionService.Object, _mockLogger.Object);
    }

    [Test]
    public void Constructor_NullEncryptionService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EncryptFilesFunction(null!, _mockLogger.Object));
    }

    [Test]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EncryptFilesFunction(_mockEncryptionService.Object, null!));
    }

    [Test]
    public async Task Run_ServiceEncryptsFiles_ReturnsOkObjectResult()
    {
        _mockEncryptionService
            .Setup(s => s.EncryptFilesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);

        var result = await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
    }

    [Test]
    public async Task Run_ServiceEncryptsFiles_ResponseBodyContainsCount()
    {
        _mockEncryptionService
            .Setup(s => s.EncryptFilesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);

        var result = (OkObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);

        Assert.That(json, Does.Contain("3"));
    }

    [Test]
    public async Task Run_ServiceEncryptsZeroFiles_ReturnsOkWithZero()
    {
        _mockEncryptionService
            .Setup(s => s.EncryptFilesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var result = (OkObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result.StatusCode, Is.Null.Or.EqualTo(StatusCodes.Status200OK));
    }

    [Test]
    public async Task Run_ServiceThrows_Returns500ObjectResult()
    {
        _mockEncryptionService
            .Setup(s => s.EncryptFilesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("no public key"));

        var result = await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<ObjectResult>());
        Assert.That(((ObjectResult)result).StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
    }

    [Test]
    public async Task Run_ServiceThrows_ResponseBodyContainsErrorDetail()
    {
        _mockEncryptionService
            .Setup(s => s.EncryptFilesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("no public key"));

        var result = (ObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);

        Assert.That(json, Does.Contain("no public key"));
    }

    [Test]
    public async Task Run_PassesCancellationTokenToService()
    {
        using var cts = new CancellationTokenSource();
        _mockEncryptionService
            .Setup(s => s.EncryptFilesAsync(cts.Token))
            .ReturnsAsync(1);

        await _sut.Run(new DefaultHttpContext().Request, cts.Token);

        _mockEncryptionService.Verify(
            s => s.EncryptFilesAsync(cts.Token), Times.Once);
    }
}
