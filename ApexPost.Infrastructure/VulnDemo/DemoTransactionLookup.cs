using System.Data;
using Microsoft.Data.SqlClient;

namespace ApexPost.Infrastructure.VulnDemo;

/// <summary>
/// WEEK 6 A2 DEMO (branch week6-vuln-demo only, never merged). FIXED: the transaction number is sent as a typed
/// parameter, so SQL Server treats it as data and never as SQL text, whatever it contains.
/// </summary>
public sealed class DemoTransactionLookup(string connectionString)
{
    private const string CountSql = "SELECT COUNT(*) FROM dbo.CounterTransactions WHERE TransactionNumber = @transactionNumber";

    public async Task<int> CountByNumberAsync(string transactionNumber, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = CountSql;
        command.Parameters.Add(new SqlParameter("@transactionNumber", SqlDbType.VarChar, 40) { Value = transactionNumber });
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }
}
