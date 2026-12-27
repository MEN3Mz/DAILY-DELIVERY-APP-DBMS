using System.Data;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

internal static class MarketplaceProcedure
{
    internal static SqlParameter Parameter(string name, SqlDbType type, object? value, int size = 0) =>
        new(name, type, size) { Value = value ?? DBNull.Value };

    internal static async Task<int> ExecuteAsync(SqlConnection connection, SqlTransaction transaction,
        string procedure, CancellationToken token, params SqlParameter[] parameters)
    {
        await using var command = new SqlCommand(procedure, connection, transaction)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.AddRange(parameters);
        var result = command.Parameters.Add("@return_code", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(token);
        return (int)result.Value;
    }
}
