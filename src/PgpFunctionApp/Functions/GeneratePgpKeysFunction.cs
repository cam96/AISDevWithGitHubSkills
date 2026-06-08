using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using PgpFunctionApp.Services;

namespace PgpFunctionApp.Functions;

/// <summary>
/// HTTP-triggered function that generates a PGP RSA-4096 key pair and stores
/// the ASCII-armored public and private keys in the configured blob container.
/// </summary>
public sealed class GeneratePgpKeysFunction
{
    private readonly IPgpKeyService _pgpKeyService;
    private readonly ILogger<GeneratePgpKeysFunction> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="GeneratePgpKeysFunction"/>.
    /// </summary>
    /// <param name="pgpKeyService">The PGP key generation service.</param>
    /// <param name="logger">The logger.</param>
    public GeneratePgpKeysFunction(IPgpKeyService pgpKeyService, ILogger<GeneratePgpKeysFunction> logger)
    {
        ArgumentNullException.ThrowIfNull(pgpKeyService);
        ArgumentNullException.ThrowIfNull(logger);

        _pgpKeyService = pgpKeyService;
        _logger = logger;
    }

    /// <summary>
    /// Generates a new PGP key pair and stores it in blob storage.
    /// </summary>
    /// <param name="req">The incoming HTTP POST request.</param>
    /// <param name="cancellationToken">A cancellation token bound to the request lifetime.</param>
    /// <returns>
    /// <c>200 OK</c> with a success message, or <c>500 Internal Server Error</c> on failure.
    /// </returns>
    [Function(nameof(GeneratePgpKeysFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "generate-pgp-keys")]
        HttpRequest req,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Received request to generate PGP key pair.");

        try
        {
            await _pgpKeyService.GenerateAndStoreKeyPairAsync(cancellationToken);

            _logger.LogInformation("PGP key pair generated and stored successfully.");
            return new OkObjectResult(new { message = "PGP key pair generated and stored successfully." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate PGP key pair.");
            return new ObjectResult(new { error = "Failed to generate PGP key pair.", detail = ex.Message })
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }
    }
}
