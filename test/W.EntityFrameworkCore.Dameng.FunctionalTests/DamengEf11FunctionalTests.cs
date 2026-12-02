using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace W.EntityFrameworkCore.Dameng.FunctionalTests;

public sealed class DamengEf11FunctionalTests
{
    [Fact]
    [Trait("Category", "OfflineFixture")]
    public void FullJoinAndFlattenedComplexKeysAndIndexesGenerateDamengSql()
    {
        using var context = CreateContext(null);
        var threshold = 2;
        var sql = Join(context, threshold).ToQueryString();
        Assert.Contains("FULL JOIN", sql, StringComparison.Ordinal);
        Assert.Contains(":threshold", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("@threshold", sql, StringComparison.Ordinal);

        var ddl = context.Database.GenerateCreateScript();
        Assert.Contains("PRIMARY KEY (\"Details_Id\")", ddl, StringComparison.Ordinal);
        Assert.Contains("CREATE INDEX \"IX_Items_Details_Score\" ON \"Items\" (\"Details_Score\")", ddl, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Category", "OfflineFixture")]
    [InlineData("lob")]
    [InlineData("json")]
    [InlineData("identity")]
    public void UnsupportedComplexMappingsFailBeforeSqlGeneration(string kind)
    {
        using var context = CreateContext(null, kind: kind);
        var expected = kind switch
        {
            "lob" => "cannot be used in a key or ordinary index",
            "json" => "Dameng does not support indexes on JSON paths",
            _ => "strategy on complex key property"
        };
        var exception = Record.Exception(() => context.Database.GenerateCreateScript());
        Assert.NotNull(exception);
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "OfflineFixture")]
    public void JsonPathIndexMigrationOperationIsRejected()
    {
        using var context = CreateContext(null);
        var operation = new CreateIndexOperation { Name = "IX_Json", Table = "Items", Columns = ["Details"] };
        operation[RelationalAnnotationNames.JsonIndexPaths] = new[] { "$.Score" };

        var generator = context.GetService<IMigrationsSqlGenerator>();
        var exception = Assert.Throws<NotSupportedException>(() => generator.Generate([operation]));
        Assert.Contains("indexes on JSON paths", exception.Message, StringComparison.Ordinal);
    }

    [DamengFact]
    public async Task FullJoinMinMaxAndComplexKeyRoundTrip()
    {
        var tableName = "EF11_" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        await using var context = CreateContext(DamengTestEnvironment.GetRequiredConnectionString(), tableName);
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        var ddl = DamengScriptExecutor.SplitStatements(context.Database.GenerateCreateScript());
        var tableCreated = false;
        try
        {
            foreach (var statement in ddl)
            {
                await context.Database.ExecuteSqlRawAsync(statement);
                tableCreated = true;
            }

            context.Items.AddRange(
                new Item { Details = new Details { Id = 1, Score = "c" } },
                new Item { Details = new Details { Id = 2, Score = "a" } },
                new Item { Details = new Details { Id = 3, Score = "b" } });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            var joined = await Join(context, 2).ToListAsync();
            Assert.Equal(
                [(1, null), (2, 2), (null, 3)],
                joined.Select(pair => (pair.Left, pair.Right)).OrderBy(pair => pair.Item1 ?? pair.Item2));
            Assert.Equal(1, (await context.Items.MaxByAsync(item => item.Details.Score))!.Details.Id);
            Assert.Equal(2, (await context.Items.MinByAsync(item => item.Details.Score))!.Details.Id);

            var item = await context.Items.SingleAsync(item => item.Details.Id == 2);
            item.Details.Score = "z";
            Assert.Equal(1, await context.SaveChangesAsync());
            context.ChangeTracker.Clear();
            var reloaded = await context.Items.SingleAsync(item => item.Details.Id == 2);
            Assert.Equal("z", reloaded.Details.Score);
            context.Items.Remove(reloaded);
            Assert.Equal(1, await context.SaveChangesAsync());
            Assert.False(await context.Items.AnyAsync(item => item.Details.Id == 2));
        }
        finally
        {
            if (tableCreated)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = $"""DROP TABLE "{tableName}" """;
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    private static IQueryable<JoinedKeys> Join(TestContext context, int threshold)
        => context.Items.Where(item => item.Details.Id <= threshold).FullJoin(
            context.Items.Where(item => item.Details.Id >= threshold),
            item => item.Details.Id,
            item => item.Details.Id,
            (left, right) => new JoinedKeys(
                left == null ? null : left.Details.Id,
                right == null ? null : right.Details.Id));

    private static TestContext CreateContext(string? connectionString, string table = "Items", string kind = "regular")
        => new(new DbContextOptionsBuilder<TestContext>()
            .UseDamengUnderTest(connectionString)
            .ReplaceService<IModelCacheKeyFactory, TestModelCacheKeyFactory>()
            .Options, table, kind);

    private sealed record JoinedKeys(int? Left, int? Right);

    private sealed class Item
    {
        public int Id { get; set; }
        public Details Details { get; set; } = new();
    }

    private sealed class Details
    {
        public int Id { get; set; }
        public string Score { get; set; } = "";
    }

    private sealed class TestContext(DbContextOptions<TestContext> options, string table, string kind)
        : DbContext(options)
    {
        public string Table { get; } = table;
        public string Kind { get; } = kind;
        public DbSet<Item> Items => Set<Item>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<Item>();
            entity.ToTable(Table);
            var details = entity.ComplexProperty(item => item.Details).IsRequired();
            if (Kind == "json")
            {
                details.ToJson();
                entity.HasIndex("Details.Score");
                return;
            }

            entity.Ignore(item => item.Id);
            entity.HasKey(item => item.Details.Id);
            var key = entity.Property(item => item.Details.Id).ValueGeneratedNever();
            if (Kind == "identity")
            {
                key.UseDamengIdentityColumn();
            }

            var score = entity.Property(item => item.Details.Score).HasMaxLength(20);
            if (Kind == "lob")
            {
                score.HasColumnType("NCLOB");
            }

            entity.HasIndex(item => item.Details.Score);
        }
    }

    private sealed class TestModelCacheKeyFactory : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime)
            => context is TestContext testContext
                ? (context.GetType(), testContext.Table, testContext.Kind, designTime)
                : (object)(context.GetType(), designTime);
    }
}
