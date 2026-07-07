using System.Globalization;
using System.Net.Http;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AegisVault.Api.Data.Interfaces.App;
using AegisVault.Api.Domain.Entities.App;
using Microsoft.Extensions.Configuration;

namespace AegisVault.Api.Domain.Controls;

public class BlockExplorerImportControl
{
    private const string DefaultProvider = "Etherscan";
    private const int MaxImport = 100;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly iBlockExplorerImportMapper blockExplorerImportMapper;
    private readonly iWalletProfileMapper walletProfileMapper;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly IConfiguration configuration;
    private readonly RiskEvaluationControl riskEvaluationControl;

    public BlockExplorerImportControl(
        iBlockExplorerImportMapper blockExplorerImportMapper,
        iWalletProfileMapper walletProfileMapper,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        RiskEvaluationControl riskEvaluationControl)
    {
        this.blockExplorerImportMapper = blockExplorerImportMapper;
        this.walletProfileMapper = walletProfileMapper;
        this.httpClientFactory = httpClientFactory;
        this.configuration = configuration;
        this.riskEvaluationControl = riskEvaluationControl;
    }

    public async Task<ImportBatchResponse> CreateImportBatchAsync(
        Guid userId,
        Guid walletProfileId,
        CreateImportBatchRequest request,
        CancellationToken cancellationToken)
    {
        var wallet = await GetOwnedWalletOrThrowAsync(userId, walletProfileId, cancellationToken);

        if (!wallet.IsActive)
        {
            throw new InvalidOperationException("Cannot import history for a deactivated wallet profile.");
        }

        if (wallet.OwnershipStatus != WalletOwnershipStatus.VERIFIED)
        {
            throw new InvalidOperationException("Wallet ownership must be verified before importing transaction history.");
        }

        var now = DateTimeOffset.UtcNow;
        var batch = new BlockExplorerImport
        {
            ImportBatchId = Guid.NewGuid(),
            WalletProfileId = wallet.WalletProfileId,
            InitiatedByUserId = wallet.UserId,
            ProviderName = string.IsNullOrWhiteSpace(request.ProviderName) ? DefaultProvider : request.ProviderName.Trim(),
            ImportStatus = ImportStatus.IN_PROGRESS,
            ImportedCount = 0,
            StartedAt = now,
        };

        await blockExplorerImportMapper.AddAsync(batch, cancellationToken);
        await blockExplorerImportMapper.SaveChangesAsync(cancellationToken);

        try
        {
            var fetched = await FetchTransactionsAsync(wallet, cancellationToken);
            var imported = await PersistTransactionsAsync(wallet, batch.ImportBatchId, fetched, now, cancellationToken);

            batch.ImportedCount = imported;
            batch.ImportStatus = ImportStatus.COMPLETED;
            batch.CompletedAt = DateTimeOffset.UtcNow;
            await blockExplorerImportMapper.SaveChangesAsync(cancellationToken);
            return ToResponse(batch);
        }
        catch (Exception ex) when (ex is not KeyNotFoundException and not OperationCanceledException)
        {
            batch.ImportStatus = ImportStatus.FAILED;
            batch.CompletedAt = DateTimeOffset.UtcNow;
            await blockExplorerImportMapper.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException($"Import failed: {ex.Message}");
        }
    }

    public async Task<IReadOnlyList<ImportBatchResponse>> GetImportBatchesAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        _ = await GetOwnedWalletOrThrowAsync(userId, walletProfileId, cancellationToken);

        var batches = await blockExplorerImportMapper.GetByWalletProfileIdAsync(walletProfileId, cancellationToken);
        return batches.Select(ToResponse).ToList();
    }

    private async Task<WalletProfile> GetOwnedWalletOrThrowAsync(Guid userId, Guid walletProfileId, CancellationToken cancellationToken)
    {
        var wallet = await walletProfileMapper.GetByIdAsync(walletProfileId, cancellationToken);
        if (wallet is null || wallet.UserId != userId)
        {
            throw new KeyNotFoundException("Wallet profile not found.");
        }

        return wallet;
    }

    private async Task<int> PersistTransactionsAsync(
        WalletProfile wallet,
        Guid importBatchId,
        IReadOnlyList<FetchedTransaction> fetched,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (fetched.Count == 0)
        {
            return 0;
        }

        var hashes = fetched.Select(transaction => transaction.Hash).ToList();
        var existing = (await blockExplorerImportMapper.GetExistingTransactionHashesAsync(hashes, cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var toInsert = new List<TransactionRecord>();

        foreach (var transaction in fetched)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(transaction.To ?? "", "^0x[0-9a-fA-F]{40}$"))
            {
                continue;   // skip malformed rows from the external API rather than storing them
            }

            if (existing.Contains(transaction.Hash) || !seen.Add(transaction.Hash))
            {
                continue;
            }

            toInsert.Add(new TransactionRecord
            {
                TransactionId = Guid.NewGuid(),
                WalletProfileId = wallet.WalletProfileId,
                SubmittedByUserId = wallet.UserId,
                ImportBatchId = importBatchId,
                Amount = transaction.AmountEth,
                NetworkType = wallet.NetworkType,
                TransactionHash = transaction.Hash,
                RecipientAddress = transaction.To,
                TransactionTimestamp = transaction.Timestamp,
                SourceType = TransactionSourceType.BLOCK_EXPLORER_IMPORT,
                TransactionStatus = TransactionStatus.SUBMITTED,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (toInsert.Count > 0)
        {
            await blockExplorerImportMapper.AddTransactionsAsync(toInsert, cancellationToken);

            // SFR-4.3: imported records go through the same risk evaluation as manual submits
            foreach (var record in toInsert)
            {
                await riskEvaluationControl.CreateRiskEvaluationAsync(record, wallet.UserId, cancellationToken);
            }
        }

        return toInsert.Count;
    }

    private async Task<IReadOnlyList<FetchedTransaction>> FetchTransactionsAsync(WalletProfile wallet, CancellationToken cancellationToken)
    {
        var apiKey = configuration["ETHERSCAN_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("ETHERSCAN_API_KEY is not configured on the server.");
        }

        var chainId = ChainIdFor(wallet.NetworkType);
        var url = $"https://api.etherscan.io/v2/api?chainid={chainId}&module=account&action=txlist" +
                  $"&address={Uri.EscapeDataString(wallet.WalletAddress)}&startblock=0&endblock=99999999" +
                  $"&page=1&offset={MaxImport}&sort=desc&apikey={Uri.EscapeDataString(apiKey)}";

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        using var response = await client.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<EtherscanResponse>(stream, JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Empty response from the block explorer.");

        if (payload.Status != "1")
        {
            if (string.Equals(payload.Message, "No transactions found", StringComparison.OrdinalIgnoreCase))
            {
                return Array.Empty<FetchedTransaction>();
            }

            var detail = payload.Result.ValueKind == JsonValueKind.String ? payload.Result.GetString() : payload.Message;
            throw new InvalidOperationException($"Block explorer returned an error: {detail}");
        }

        if (payload.Result.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<FetchedTransaction>();
        }

        var transactions = new List<FetchedTransaction>();
        foreach (var element in payload.Result.EnumerateArray())
        {
            var hash = GetString(element, "hash");
            if (string.IsNullOrWhiteSpace(hash))
            {
                continue;
            }

            transactions.Add(new FetchedTransaction(
                hash,
                GetString(element, "to"),
                WeiToEth(GetString(element, "value")),
                UnixToDateTimeOffset(GetString(element, "timeStamp"))));
        }

        return transactions;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static int ChainIdFor(NetworkType network)
    {
        return network switch
        {
            NetworkType.SEPOLIA => 11155111,
            NetworkType.HOLESKY => 17000,
            _ => throw new InvalidOperationException($"Unsupported network for import: {network}."),
        };
    }

    private static decimal WeiToEth(string? wei)
    {
        if (string.IsNullOrWhiteSpace(wei) || !BigInteger.TryParse(wei, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return 0m;
        }

        try
        {
            var eth = (decimal)value / 1_000_000_000_000_000_000m;
            return Math.Round(eth, 8, MidpointRounding.ToZero);
        }
        catch (OverflowException)
        {
            return 0m;
        }
    }

    private static DateTimeOffset? UnixToDateTimeOffset(string? unixSeconds)
    {
        return long.TryParse(unixSeconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
    }

    private static ImportBatchResponse ToResponse(BlockExplorerImport batch)
    {
        return new ImportBatchResponse(
            batch.ImportBatchId,
            batch.WalletProfileId,
            batch.InitiatedByUserId,
            batch.ProviderName,
            batch.ImportStatus,
            batch.ImportedCount,
            batch.StartedAt,
            batch.CompletedAt);
    }

    private sealed record FetchedTransaction(string Hash, string? To, decimal AmountEth, DateTimeOffset? Timestamp);

    private sealed class EtherscanResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("result")]
        public JsonElement Result { get; set; }
    }
}

public sealed record CreateImportBatchRequest(string? ProviderName);

public sealed record ImportBatchResponse(
    Guid ImportBatchId,
    Guid WalletProfileId,
    Guid InitiatedByUserId,
    string? ProviderName,
    ImportStatus ImportStatus,
    int ImportedCount,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);
