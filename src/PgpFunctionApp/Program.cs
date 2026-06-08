using Azure.Identity;
using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using PgpFunctionApp.Configuration;
using PgpFunctionApp.Services;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

// Bind PGP settings from the configuration section "PgpSettings".
// In Azure, configure via Application Settings; locally via local.settings.json.
builder.Services.Configure<PgpSettings>(builder.Configuration.GetSection(nameof(PgpSettings)));

// Register Azure Blob Storage client.
// When AzureWebJobsStorage is a URI, managed identity (DefaultAzureCredential) is used.
// When it is a connection string (e.g. Azurite locally), the connection string is used directly.
builder.Services.AddAzureClients(clientBuilder =>
{
    var storageConnection = builder.Configuration["AzureWebJobsStorage"]
        ?? throw new InvalidOperationException(
            "AzureWebJobsStorage app setting is required for blob storage.");

    if (Uri.TryCreate(storageConnection, UriKind.Absolute, out var storageUri))
    {
        // Azure-hosted: use managed identity for zero-secret authentication.
        clientBuilder.AddBlobServiceClient(storageUri);
        clientBuilder.UseCredential(new DefaultAzureCredential());
    }
    else
    {
        // Local development: use Azurite or an explicit connection string.
        clientBuilder.AddBlobServiceClient(storageConnection);
    }
});

// Register application services using interfaces for testability (DIP/SRP).
builder.Services.AddScoped<IBlobStorageService, BlobStorageService>();
builder.Services.AddScoped<IPgpKeyService, PgpKeyService>();
builder.Services.AddScoped<IEncryptionService, EncryptionService>();

if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING")))
{
    builder.Services.AddOpenTelemetry()
        .UseFunctionsWorkerDefaults()
        .UseAzureMonitorExporter();
}

builder.Build().Run();
