# PGP Function App

An Azure Functions application (.NET 9 isolated worker model) that provides three HTTP endpoints for PGP key generation, file encryption, and file decryption — all backed by Azure Blob Storage.

## Table of Contents

- [Architecture](#architecture)
- [Project Structure](#project-structure)
- [Prerequisites](#prerequisites)
- [Local Development](#local-development)
- [Endpoints](#endpoints)
- [Configuration](#configuration)
- [Running Tests](#running-tests)
- [Deployment](#deployment)

---

## Architecture

```
POST /api/generate-pgp-keys
  └─ Generates an RSA PGP key pair → stores public.asc / private.asc in the 'keys' container

POST /api/encrypt-files
  └─ Reads plaintext files from 'encryptinbox' → encrypts with public key → writes *.pgp to 'encryptedoutbox'

POST /api/decrypt-files
  └─ Reads encrypted files from 'decryptinbox' → decrypts with private key → writes plaintext to 'decryptoutbox'
```

Key design decisions:

- **PgpCore 7.1.0** for all PGP operations (key generation, encryption, decryption).
- **Managed Identity** (`DefaultAzureCredential`) when `AzureWebJobsStorage` is a URI (production); Azurite connection string for local development.
- **Dependency injection** via interfaces (`IBlobStorageService`, `IPgpKeyService`, `IEncryptionService`) for testability.
- **Template method pattern** in `BlobStorageService` to enable unit testing without hitting the Azure SDK's internal HTTP pipeline.
- **OpenTelemetry** → Azure Monitor when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set.

---

## Project Structure

```
PgpFunctionApp.slnx                   # Solution file
├── src/
│   └── PgpFunctionApp/
│       ├── Configuration/
│       │   └── PgpSettings.cs        # Bound from "PgpSettings" config section
│       ├── Functions/
│       │   ├── GeneratePgpKeysFunction.cs
│       │   ├── EncryptFilesFunction.cs
│       │   └── DecryptFilesFunction.cs
│       ├── Services/
│       │   ├── IBlobStorageService.cs
│       │   ├── BlobStorageService.cs
│       │   ├── IPgpKeyService.cs
│       │   ├── PgpKeyService.cs
│       │   ├── IEncryptionService.cs
│       │   └── EncryptionService.cs
│       ├── host.json
│       ├── local.settings.json       # Local dev only — not committed with secrets
│       └── Program.cs
└── tests/
    └── PgpFunctionApp.Tests/
        ├── Functions/                # HTTP trigger function tests
        └── Services/                 # Service layer tests
```

---

## Prerequisites

| Tool | Version |
|------|---------|
| [.NET SDK](https://dotnet.microsoft.com/download) | 9.0 |
| [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) | 4.x |
| [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) | latest (local blob emulator) |

---

## Local Development

### 1. Start Azurite

```bash
azurite --silent --location ./azurite-data --debug ./azurite-debug.log
```

Or use the **Azurite: Start** command in VS Code (requires the Azurite extension).

### 2. Start the Function App

```bash
cd src/PgpFunctionApp
func start
```

The runtime starts on `http://localhost:7071`.

### 3. Get your function key

For local development with `AuthorizationLevel.Function`, the default host key is printed at startup. Pass it as the `code` query parameter:

```
http://localhost:7071/api/generate-pgp-keys?code=<your-key>
```

---

## Endpoints

All endpoints require a function key passed as `?code=<key>` (or via the `x-functions-key` header).

### Generate PGP Keys

```
POST /api/generate-pgp-keys
```

Generates a new RSA PGP key pair and stores the ASCII-armored public and private keys in the `keys` blob container. **Overwrites any existing keys.**

**Response 200 OK**

```json
{ "message": "PGP key pair generated and stored successfully." }
```

---

### Encrypt Files

```
POST /api/encrypt-files
```

Reads all blobs from the `encryptinbox` container, encrypts each with the stored public key, and writes the result to `encryptedoutbox` with a `.pgp` extension appended.

**Response 200 OK**

```json
{ "message": "Encryption complete.", "filesEncrypted": 3 }
```

---

### Decrypt Files

```
POST /api/decrypt-files
```

Reads all blobs from the `decryptinbox` container, decrypts each with the stored private key, and writes the result to `decryptoutbox`. The `.pgp` extension is stripped from the output file name; non-`.pgp` files get a `.decrypted` suffix appended.

**Response 200 OK**

```json
{ "message": "Decryption complete.", "filesDecrypted": 3 }
```

---

## Configuration

Settings are loaded from `local.settings.json` locally and from **Application Settings** in Azure.

| Setting | Default | Description |
|---------|---------|-------------|
| `AzureWebJobsStorage` | `UseDevelopmentStorage=true` | Blob Storage connection string **or** managed identity URI |
| `FUNCTIONS_WORKER_RUNTIME` | `dotnet-isolated` | Required by the Functions host |
| `PgpSettings__Passphrase` | *(required)* | Passphrase used when generating/using the private key |
| `PgpSettings__Identity` | *(required)* | PGP identity string e.g. `"Name <email@example.com>"` |
| `PgpSettings__KeysContainer` | `keys` | Blob container for storing the key pair |
| `PgpSettings__PublicKeyBlobName` | `public.asc` | Blob name for the ASCII-armored public key |
| `PgpSettings__PrivateKeyBlobName` | `private.asc` | Blob name for the ASCII-armored private key |
| `PgpSettings__EncryptInboxContainer` | `encryptinbox` | Source container for plaintext files |
| `PgpSettings__EncryptedOutboxContainer` | `encryptedoutbox` | Destination container for encrypted files |
| `PgpSettings__DecryptInboxContainer` | `decryptinbox` | Source container for encrypted files |
| `PgpSettings__DecryptOutboxContainer` | `decryptoutbox` | Destination container for decrypted files |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | *(optional)* | Enables OpenTelemetry → Azure Monitor export |

> **Security note:** Never commit `local.settings.json` with real credentials. In Azure, use managed identity (`DefaultAzureCredential`) by setting `AzureWebJobsStorage` to the storage account URI (e.g. `https://<account>.blob.core.windows.net`).

---

## Running Tests

```bash
# Run all tests
dotnet test tests/PgpFunctionApp.Tests

# Run tests with coverage (excludes SDK-generated files)
dotnet test tests/PgpFunctionApp.Tests \
  --collect:"XPlat Code Coverage" \
  --settings coverlet.runsettings \
  --results-directory ./coverage
```

The test suite contains **79 tests** (NUnit 4, Moq) covering:

- HTTP function constructors and all execution paths
- `PgpKeyService` — key generation and storage
- `EncryptionService` — full encrypt/decrypt round-trips with real PGP keys
- `BlobStorageService` — all guard clauses, success paths, and the `GetBlobItemsAsync` template method hook

Application code achieves **100% line and branch coverage** when the `coverlet.runsettings` file excludes `Program.cs` and SDK-generated source files.

---

## Deployment

The project is structured for deployment with the [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/). Infrastructure is defined using Bicep with Azure Verified Modules (AVM) targeting the **Flex Consumption plan (FC1)**.

```bash
# Authenticate
azd auth login

# Provision infrastructure and deploy
azd up
```

Managed identity is configured automatically. After deployment, retrieve the function key from the Azure portal or with:

```bash
az functionapp keys list \
  --name <function-app-name> \
  --resource-group <resource-group>
```
