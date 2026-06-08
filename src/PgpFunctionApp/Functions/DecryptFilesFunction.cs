using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Functions;

/// <summary>
/// HTTP-triggered function that reads all PGP-encrypted files from the decrypt-inbox
/// container, decrypts them, and writes the plaintext files to the decrypt-outbox container.
/// </summary>
public sealed class DecryptFilesFunction
{
    private readonly IEncryptionService _encryptionService;
    private readonly ILogger<DecryptFilesFunction> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DecryptFilesFunction"/>.
    /// </summary>
    /// <param name="encryptionService">The PGP encryption/decryption service.</param>
    /// <param name="logger">The logger.</param>
    public DecryptFilesFunction(IEncryptionService encryptionService, ILogger<DecryptFilesFunction> logger)
    {
        ArgumentNullException.ThrowIfNull(encryptionService);
        ArgumentNullException.ThrowIfNull(logger);

        _encryptionService = encryptionService;
        _logger = logger;
    }

    /// <summary>
    /// Decrypts all PGP-encrypted files found in the decrypt-inbox container.
    /// </summary>
    /// <param name="req">The incoming HTTP POST request.</param>
    /// <param name="cancellationToken">A cancellation token bound to the request lifetime.</param>
    /// <returns>
    /// <c>200 OK</c> with the count of files decrypted, or <c>500 Internal Server Error</c> on failure.
    /// </returns>
    [Function(nameof(DecryptFilesFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "decrypt-files")]
        HttpRequest req,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Received request to decrypt files.");

        try
        {
            var filesDecrypted = await _encryptionService.DecryptFilesAsync(cancellationToken);

            _logger.LogInformation("Successfully decrypted {Count} file(s).", filesDecrypted);
            return new OkObjectResult(new
            {
                message = $"Successfully decrypted {filesDecrypted} file(s).",
                filesDecrypted
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to decrypt files.");
            return new ObjectResult(new { error = "Failed to decrypt files.", detail = ex.Message })
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }
    }
}
