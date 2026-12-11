using HTC.OrderIntakeAPI.Models.Core;
using HTC.OrderIntakeAPI.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HTC.OrderIntakeAPI.Tests;

public sealed class OrderIntakeProcessorTests
{
    [Fact]
    public async Task DuplicateMessageDoesNotCommitLoadTwice()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var processor = CreateProcessor(factory);
        var message = CapacityDecisionServiceTests.CreateMessage(
            "m-duplicate",
            new DateOnly(2026, 11, 23),
            new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero));

        var first = await processor.ProcessAsync(message, CancellationToken.None);
        var duplicate = await processor.ProcessAsync(message, CancellationToken.None);

        Assert.Equal("Accepted", first.Status);
        Assert.Equal("Duplicate", duplicate.Status);
        await using var db = await factory.CreateDbContextAsync();
        Assert.Equal(1, await db.Orders.CountAsync(order => order.Accepted));
        Assert.Single(await db.DecisionOutbox.ToListAsync());
    }

    [Fact]
    public async Task OlderCreateAfterUpdateIsStaleAndDoesNotReplaceCurrentOrder()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var processor = CreateProcessor(factory);
        var date = new DateOnly(2026, 11, 23);
        var update = CapacityDecisionServiceTests.CreateMessage(
            "m-update",
            date,
            new DateTimeOffset(2026, 11, 22, 14, 12, 0, TimeSpan.Zero),
            itemQuantity: 3,
            version: 2,
            type: "OrderUpdated");
        var create = CapacityDecisionServiceTests.CreateMessage(
            "m-create",
            date,
            new DateTimeOffset(2026, 11, 22, 14, 10, 0, TimeSpan.Zero),
            itemQuantity: 2);

        var updateResult = await processor.ProcessAsync(update, CancellationToken.None);
        var staleResult = await processor.ProcessAsync(create, CancellationToken.None);

        Assert.Equal("Accepted", updateResult.Status);
        Assert.Equal("StaleVersion", staleResult.Status);
        await using var db = await factory.CreateDbContextAsync();
        var order = await db.Orders.SingleAsync();
        Assert.Equal(2, order.Version);
        Assert.Equal(3, order.ItemCount);
        Assert.Single(await db.DecisionOutbox.ToListAsync());
    }

    [Fact]
    public async Task NewerAcceptedVersionReplacesPriorCommittedOrderLoad()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var provider = CreateProvider(maxOrders: 1, maxItems: 5);
        var processor = new OrderIntakeProcessor(
            factory,
            provider,
            new CapacityDecisionService(provider),
            new StripedLockProvider());
        var shipDate = new DateOnly(2026, 11, 23);
        var sentAt = new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero);
        var create = CapacityDecisionServiceTests.CreateMessage(
            "m-v1",
            shipDate,
            sentAt,
            itemQuantity: 2);
        var update = CapacityDecisionServiceTests.CreateMessage(
            "m-v2",
            shipDate,
            sentAt.AddMinutes(1),
            itemQuantity: 4,
            version: 2,
            type: "OrderUpdated");

        Assert.Equal("Accepted", (await processor.ProcessAsync(create, CancellationToken.None)).Status);
        Assert.Equal("Accepted", (await processor.ProcessAsync(update, CancellationToken.None)).Status);
        await using var db = await factory.CreateDbContextAsync();
        Assert.Equal(1, await db.Orders.CountAsync(order => order.Accepted));
        Assert.Equal(4, await db.Orders.Where(order => order.Accepted).SumAsync(order => order.ItemCount));
    }

    [Fact]
    public async Task ConcurrentMessagesCannotExceedOrderCapacity()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var provider = CreateProvider(maxOrders: 1);
        var processor = new OrderIntakeProcessor(
            factory,
            provider,
            new CapacityDecisionService(provider),
            new StripedLockProvider());
        var shipDate = new DateOnly(2026, 11, 23);
        var sentAt = new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero);
        var messages = new[]
        {
            CapacityDecisionServiceTests.CreateMessage("m-a", shipDate, sentAt, orderId: "O-A"),
            CapacityDecisionServiceTests.CreateMessage("m-b", shipDate, sentAt, orderId: "O-B")
        };

        var results = await Task.WhenAll(messages.Select(message =>
            processor.ProcessAsync(message, CancellationToken.None)));

        Assert.Single(results, result => result.Status == "Accepted");
        Assert.Single(results, result => result.ReasonCodes.Contains("NO_ORDER_CAPACITY"));
        await using var db = await factory.CreateDbContextAsync();
        Assert.Equal(1, await db.Orders.CountAsync(order => order.Accepted));
    }

    [Fact]
    public async Task ConcurrentIndependentCapacityKeysAreProcessedSafely()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var processor = CreateProcessor(factory);
        var sentAt = new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero);
        var messages = new[]
        {
            CapacityDecisionServiceTests.CreateMessage("m-date-a", new DateOnly(2026, 11, 23), sentAt),
            CapacityDecisionServiceTests.CreateMessage(
                "m-date-b",
                new DateOnly(2026, 11, 24),
                sentAt,
                orderId: "O-other-date")
        };

        var results = await Task.WhenAll(messages.Select(message =>
            processor.ProcessAsync(message, CancellationToken.None)));

        Assert.All(results, result => Assert.Equal("Accepted", result.Status));
        await using var db = await factory.CreateDbContextAsync();
        Assert.Equal(2, await db.Orders.CountAsync(order => order.Accepted));
    }

    [Fact]
    public async Task InvalidInputIsRecordedAsProcessingError()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var processor = CreateProcessor(factory);
        var invalid = CapacityDecisionServiceTests.CreateMessage(
            "m-invalid",
            new DateOnly(2026, 11, 23),
            new DateTimeOffset(2026, 11, 22, 14, 0, 0, TimeSpan.Zero),
            itemQuantity: 0,
            storeId: "unknown");

        var result = await processor.ProcessAsync(invalid, CancellationToken.None);

        Assert.Equal("ProcessingError", result.Status);
        Assert.Contains("Unknown store", result.Detail);
        Assert.Contains("positive quantity", result.Detail);
        await using var db = await factory.CreateDbContextAsync();
        Assert.Empty(await db.Orders.ToListAsync());
        Assert.Single(await db.ProcessingErrors.ToListAsync());
    }

    [Fact]
    public async Task SuppliedFixtureHasDeterministicOutcomeForEveryMessage()
    {
        await using var connection = await CreateDatabaseConnectionAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        var dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter());
        var configuration = JsonSerializer.Deserialize<CapacityConfiguration>(
            await File.ReadAllTextAsync(Path.Combine(dataDirectory, "capacity-config.json")),
            jsonOptions)!;
        var messages = JsonSerializer.Deserialize<List<OrderMessage>>(
            await File.ReadAllTextAsync(Path.Combine(dataDirectory, "order-messages.json")),
            jsonOptions)!;
        var provider = new CapacityDecisionServiceTests.TestConfigurationProvider(configuration);
        var processor = new OrderIntakeProcessor(
            factory,
            provider,
            new CapacityDecisionService(provider),
            new StripedLockProvider());
        var results = new List<HTC.OrderIntakeAPI.Models.MiddleLayer.ProcessMessageResult>();

        foreach (var message in messages)
        {
            results.Add(await processor.ProcessAsync(message, CancellationToken.None));
        }

        var expected = new[]
        {
            ("m-001", "Accepted", Array.Empty<string>()),
            ("m-001", "Duplicate", Array.Empty<string>()),
            ("m-003", "Accepted", Array.Empty<string>()),
            ("m-004", "StaleVersion", Array.Empty<string>()),
            ("m-005", "Accepted", Array.Empty<string>()),
            ("m-006", "Rejected", new[] { "NO_ORDER_CAPACITY" }),
            ("m-007", "Rejected", new[] { "PAST_CUTOFF" }),
            ("m-008", "Rejected", new[] { "STORE_SHUT_OFF", "NO_ORDER_CAPACITY", "NO_ITEM_CAPACITY" }),
            ("m-009", "Accepted", Array.Empty<string>()),
            ("m-010", "Rejected", new[] { "CARRIER_UNAVAILABLE" }),
            ("m-011", "Rejected", new[] { "PAST_CUTOFF" }),
            ("m-012", "Accepted", Array.Empty<string>()),
            ("m-013", "Rejected", new[] { "NO_ITEM_CAPACITY" }),
            ("m-014", "Accepted", Array.Empty<string>()),
            ("m-015", "ProcessingError", Array.Empty<string>()),
            ("m-016", "Rejected", new[] { "NO_ORDER_CAPACITY", "NO_ITEM_CAPACITY" })
        };

        Assert.Equal(expected.Length, results.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index].Item1, results[index].MessageId);
            Assert.Equal(expected[index].Item2, results[index].Status);
            Assert.Equal(expected[index].Item3, results[index].ReasonCodes);
        }

        await using var db = await factory.CreateDbContextAsync();
        Assert.Equal(13, await db.DecisionOutbox.CountAsync());
        Assert.Equal(1, await db.ProcessingErrors.CountAsync());
    }

    private static async Task<SqliteConnection> CreateDatabaseConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new TestDbContextFactory(CreateOptions(connection));
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        return connection;
    }

    private static DbContextOptions<AppDbContext> CreateOptions(SqliteConnection connection) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

    private static OrderIntakeProcessor CreateProcessor(TestDbContextFactory factory)
    {
        var provider = CreateProvider();
        return new OrderIntakeProcessor(
            factory,
            provider,
            new CapacityDecisionService(provider),
            new StripedLockProvider());
    }

    private static CapacityDecisionServiceTests.TestConfigurationProvider CreateProvider(
        int maxOrders = 3,
        int maxItems = 20)
    {
        var configuration = new CapacityConfiguration
        {
            Stores =
            [
                new StoreDefinition
                {
                    StoreId = "101",
                    TimeZone = "America/Detroit",
                    Carriers = ["PARCEL"],
                    BaseSchedules =
                    [
                        CapacityDecisionServiceTests.CreateSchedule(
                            new DateOnly(2026, 1, 5),
                            maxOrders,
                            maxItems)
                    ]
                }
            ],
            Carriers =
            [
                new CarrierDefinition
                {
                    CarrierCode = "PARCEL",
                    PickupWindow = new PickupWindow { Start = new TimeOnly(12, 0), End = new TimeOnly(15, 0) },
                    FulfillmentBufferMinutes = 60,
                    StagingBufferMinutes = 30
                }
            ]
        };
        return new CapacityDecisionServiceTests.TestConfigurationProvider(configuration);
    }

    private sealed class TestDbContextFactory(DbContextOptions<AppDbContext> options)
        : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AppDbContext(options));
    }
}
