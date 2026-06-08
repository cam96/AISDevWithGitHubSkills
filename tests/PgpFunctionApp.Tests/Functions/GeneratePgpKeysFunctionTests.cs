using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using PgpFunctionApp.Functions;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Tests.Functions;

/// <summary>
/// Unit tests for <see cref="GeneratePgpKeysFunction"/>.
/// </summary>
[TestFixture]
public class GeneratePgpKeysFunctionTests
{
    private Mock<IPgpKeyService> _mockPgpKeyService = null!;
    private Mock<ILogger<GeneratePgpKeysFunction>> _mockLogger = null!;
    private GeneratePgpKeysFunction _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockPgpKeyService = new Mock<IPgpKeyService>();
        _mockLogger = new Mock<ILogger<GeneratePgpKeysFunction>>();
        _sut = new GeneratePgpKeysFunction(_mockPgpKeyService.Object, _mockLogger.Object);
    }

    [Test]
    public void Constructor_NullPgpKeyService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new GeneratePgpKeysFunction(null!, _mockLogger.Object));
    }

    [Test]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new GeneratePgpKeysFunction(_mockPgpKeyService.Object, null!));
    }

    [Test]
    public async Task Run_ServiceSucceeds_ReturnsOkObjectResult()
    {
        _mockPgpKeyService
            .Setup(s => s.GenerateAndStoreKeyPairAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
    }

    [Test]
    public async Task Run_ServiceSucceeds_ResponseMessageIndicatesSuccess()
    {
        _mockPgpKeyService
            .Setup(s => s.GenerateAndStoreKeyPairAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = (OkObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);

        Assert.That(json, Does.Contain("generated"));
    }

    [Test]
    public async Task Run_ServiceThrows_Returns500ObjectResult()
    {
        _mockPgpKeyService
            .Setup(s => s.GenerateAndStoreKeyPairAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("key gen failed"));

        var result = await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<ObjectResult>());
        Assert.That(((ObjectResult)result).StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
    }

    [Test]
    public async Task Run_ServiceThrows_ResponseBodyContainsErrorDetail()
    {
        _mockPgpKeyService
            .Setup(s => s.GenerateAndStoreKeyPairAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("key gen failed"));

        var result = (ObjectResult)await _sut.Run(new DefaultHttpContext().Request, CancellationToken.None);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);

        Assert.That(json, Does.Contain("key gen failed"));
    }

    [Test]
    public async Task Run_PassesCancellationTokenToService()
    {
        using var cts = new CancellationTokenSource();
        _mockPgpKeyService
            .Setup(s => s.GenerateAndStoreKeyPairAsync(cts.Token))
            .Returns(Task.CompletedTask);

        await _sut.Run(new DefaultHttpContext().Request, cts.Token);

        _mockPgpKeyService.Verify(
            s => s.GenerateAndStoreKeyPairAsync(cts.Token), Times.Once);
    }
}
