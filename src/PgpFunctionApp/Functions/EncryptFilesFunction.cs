using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Functions;

/// <summary>
/// HTTP-triggered function that reads all plaintext files from the encrypt-inbox
/// container, PGP-encrypts them, and writes the results to the encrypted-outbox container.
/// </summary>
public sealed class EncryptFilesFunction
{
    private readonly IEncryptionService _encryptionService;
    private readonly ILogger<EncryptFilesFunction> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="EncryptFilesFunction"/>.
    /// </summary>
    /// <param name="encryptionService">The PGP encryption/decryption service.</param>
    /// <param name="logger">The logger.</param>
    public EncryptFilesFunction(IEncryptionService encryptionService, ILogger<EncryptFilesFunction> logger)
    {
        ArgumentNullException.ThrowIfNull(encryptionService);
        ArgumentNullException.ThrowIfNull(logger);

        _encryptionService = encryptionService;
        _logger = logger;
    }

    /// <summary>
    /// Encrypts all plaintext files found in the encrypt-inbox container.
    /// </summary>
    /// <param name="req">The incoming HTTP POST request.</param>
    /// <param name="cancellationToken">A cancellation token bound to the request lifetime.</param>
    /// <returns>
    /// <c>200 OK</c> with the count of files encrypted, or <c>500 Internal Server Error</c> on failure.
    /// </returns>
    [Function(nameof(EncryptFilesFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "encrypt-files")]
        HttpRequest req,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Received request to encrypt files.");

        try
        {
            var filesEncrypted = await _encryptionService.EncryptFilesAsync(cancellationToken);

            _logger.LogInformation("Successfully encrypted {Count} file(s).", filesEncrypted);
            return new OkObjectResult(new
            {
                message = $"Successfully encrypted {filesEncrypted} file(s).",
                filesEncrypted
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to encrypt files.");
            return new ObjectResult(new { error = "Failed to encrypt files.", detail = ex.Message })
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }
    }
}
