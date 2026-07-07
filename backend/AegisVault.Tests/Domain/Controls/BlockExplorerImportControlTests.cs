using AegisVault.Api.Domain.Controls;
using AegisVault.Api.Domain.Entities.App;
using AegisVault.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AegisVault.Tests.Domain.Controls;

// FR-4.6: import historical transactions for a wallet from a block explorer.
// SFR-4.8: import is permitted only for ownership-verified wallets.
// SFR-4.9: validate external data against expected schema/values before storage.
// SFR-4.10: imported records carry a source indicator distinguishing them from manual submissions.
public class BlockExplorerImportControlTests
{
    private const string ValidAddress = "0x1234567890abcdef1234567890abcdef12345678";

    private readonly FakeBlockExplorerImportMapper _imports = new();
    private readonly FakeWalletProfileMapper _wallets = new();

    private WalletProfile SeedWallet(Guid userId, bool isActive = true, WalletOwnershipStatus ownershipStatus = WalletOwnershipStatus.VERIFIED)
    {
        var wallet = new WalletProfile
        {
            WalletProfileId = Guid.NewGuid(),
            UserId = userId,
            WalletLabel = "Imported",
            WalletAddress = ValidAddress,
            NetworkType = NetworkType.SEPOLIA,
            OwnershipStatus = ownershipStatus,
            IsActive = isActive,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        _wallets.Store.Add(wallet);
        return wallet;
    }

    private BlockExplorerImportControl CreateControl(string responseBody, bool withApiKey = true)
    {
        var settings = new Dictionary<string, string?>();
        if (withApiKey)
        {
            settings["ETHERSCAN_API_KEY"] = "test-api-key";
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
                var riskControl = new RiskEvaluationControl(
                    new FakeSystemRiskParametersMapper(),
                    new FakeUserRiskThresholdMapper(),
                    new FakeRiskEvaluationWriteMapper(),
                    new FakeTrustedRecipientMapper(),
                    new FakeTransactionRecordMapper()
                );
                return new BlockExplorerImportControl(_imports, _wallets, new StubHttpClientFactory(responseBody), config, riskControl);
    }

    private static string EtherscanOk(string resultArrayJson)
        => $"{{\"status\":\"1\",\"message\":\"OK\",\"result\":{resultArrayJson}}}";

    private static string Tx(string hash, string to, string valueWei, string timeStamp)
        => $"{{\"hash\":\"{hash}\",\"to\":\"{to}\",\"value\":\"{valueWei}\",\"timeStamp\":\"{timeStamp}\"}}";

    // ---- security: ownership isolation & wallet state ----

    [Fact]
    public async Task CreateImportBatchAsync_OtherUsersWallet_ThrowsNotFound()
    {
        var owner = Guid.NewGuid();
        var wallet = SeedWallet(owner);
        var control = CreateControl(EtherscanOk("[]"));

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => control.CreateImportBatchAsync(Guid.NewGuid(), wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None));

        Assert.Empty(_imports.Batches);
    }

    [Fact]
    public async Task CreateImportBatchAsync_UnverifiedWallet_ThrowsAndImportsNothing()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId, ownershipStatus: WalletOwnershipStatus.UNVERIFIED);
        var control = CreateControl(EtherscanOk("[]"));

        // SFR-4.8: history import requires proven wallet ownership.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.CreateImportBatchAsync(userId, wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None));

        Assert.Empty(_imports.Batches);
        Assert.Empty(_imports.Transactions);
    }

    [Fact]
    public async Task CreateImportBatchAsync_DeactivatedWallet_Throws()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId, isActive: false);
        var control = CreateControl(EtherscanOk("[]"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.CreateImportBatchAsync(userId, wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None));
    }

    [Fact]
    public async Task CreateImportBatchAsync_MissingApiKey_FailsImportAndMarksBatchFailed()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);
        var control = CreateControl(EtherscanOk("[]"), withApiKey: false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => control.CreateImportBatchAsync(userId, wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None));

        Assert.Equal(ImportStatus.FAILED, _imports.Batches.Single().ImportStatus);
        Assert.Empty(_imports.Transactions);
    }

    // ---- functional + SFR-4.10: source tagging ----

    [Fact]
    public async Task CreateImportBatchAsync_ValidResponse_TagsImportedRecordsAsBlockExplorerImport()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);
        var body = EtherscanOk("[" +
            Tx("0xaaa", "0x1111111111111111111111111111111111111111", "1000000000000000000", "1700000000") + "," +
            Tx("0xbbb", "0x2222222222222222222222222222222222222222", "500000000000000000", "1700000100") + "]");
        var control = CreateControl(body);

        var response = await control.CreateImportBatchAsync(userId, wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None);

        Assert.Equal(ImportStatus.COMPLETED, response.ImportStatus);
        Assert.Equal(2, response.ImportedCount);
        Assert.Equal(2, _imports.Transactions.Count);
        Assert.All(_imports.Transactions, t =>
        {
            Assert.Equal(TransactionSourceType.BLOCK_EXPLORER_IMPORT, t.SourceType);
            Assert.Equal(wallet.WalletProfileId, t.WalletProfileId);
            Assert.Equal(TransactionStatus.SUBMITTED, t.TransactionStatus);
        });
        // 1 wei-ETH conversion sanity check (1e18 wei == 1 ETH).
        Assert.Contains(_imports.Transactions, t => t.Amount == 1m);
    }

    // ---- SFR-4.9: schema/value validation before storage ----

    [Fact]
    public async Task CreateImportBatchAsync_SkipsEntriesWithoutHashAndDeduplicates()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);
        _imports.ExistingHashes.Add("0xalreadystored");
        var body = EtherscanOk("[" +
            Tx("0xnew", "0x3333333333333333333333333333333333333333", "1000000000000000000", "1700000000") + "," +
            "{\"to\":\"0x3333333333333333333333333333333333333333\",\"value\":\"1\",\"timeStamp\":\"1700000000\"}" + "," + // no hash -> skipped
            Tx("0xalreadystored", "0x3333333333333333333333333333333333333333", "1", "1700000000") + "," +                // already stored -> skipped
            Tx("0xnew", "0x3333333333333333333333333333333333333333", "1", "1700000000") + "]");                          // duplicate in batch -> skipped                        // duplicate in batch -> skipped

        var control = CreateControl(body);

        var response = await control.CreateImportBatchAsync(userId, wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None);

        Assert.Equal(1, response.ImportedCount);
        var stored = Assert.Single(_imports.Transactions);
        Assert.Equal("0xnew", stored.TransactionHash);
    }

    [Fact]
    public async Task CreateImportBatchAsync_NoTransactionsFound_CompletesWithZero()
    {
        var userId = Guid.NewGuid();
        var wallet = SeedWallet(userId);
        var control = CreateControl("{\"status\":\"0\",\"message\":\"No transactions found\",\"result\":[]}");

        var response = await control.CreateImportBatchAsync(userId, wallet.WalletProfileId, new CreateImportBatchRequest(null), CancellationToken.None);

        Assert.Equal(ImportStatus.COMPLETED, response.ImportStatus);
        Assert.Equal(0, response.ImportedCount);
        Assert.Empty(_imports.Transactions);
    }
}
