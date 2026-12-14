using Microsoft.Data.SqlClient;

namespace ApexPost.Infrastructure.VulnDemo;

/// <summary>
/// WEEK 6 A2 DEMO (branch week6-vuln-demo only, never merged). DELIBERATELY VULNERABLE: SQL injection.
/// The transaction number is concatenated into the SQL text, so input such as <c>' OR '1'='1</c> changes the query.
/// </summary>
public sealed class DemoTransactionLookup(string connectionString)
{
    public async Task<int> CountByNumberAsync(string transactionNumber, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM dbo.CounterTransactions WHERE TransactionNumber = '" + transactionNumber + "'";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }
}
