using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.VulnDemo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.IntegrationTests.SqlServer;

/// <summary>
/// WEEK 6 A2 DEMO (branch week6-vuln-demo only): regression test for the SQL injection fix D-01. Against the
/// vulnerable version the payload turned the WHERE clause into "always true" and counted every transaction.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class VulnDemoTests(SqlServerTestDatabase database)
{
    [Fact]
    public async Task Sql_injection_payload_is_treated_as_data()
    {
        var lookup = new DemoTransactionLookup(database.ConnectionString);

        var count = await lookup.CountByNumberAsync("' OR '1'='1");

        Assert.Equal(0, count);
    }

    [Fact]
    public async Task A_real_transaction_number_is_still_found()
    {
        string transactionNumber;
        await using (var scope = database.Services.CreateAsyncScope())
        {
            transactionNumber = await scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().CounterTransactions
                .AsNoTracking()
                .Select(row => row.TransactionNumber)
                .FirstAsync();
        }

        var count = await new DemoTransactionLookup(database.ConnectionString).CountByNumberAsync(transactionNumber);

        Assert.Equal(1, count);
    }
}
