using System.Data;
using Frontend.ViewModels;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

public sealed class CustomerAddressDatabase(IConfiguration configuration)
{
    private readonly string? connectionString = configuration.GetConnectionString("Marketplace");

    private const string CartZoneSql = """
    SELECT active_zone_id FROM dbo.h_CustomerProfile(@customer_id)
    WHERE active_zone_id IS NOT NULL
      AND EXISTS (SELECT 1 FROM dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id)));
    """;

    public async Task<(IReadOnlyList<CustomerSavedAddress> Addresses, decimal? WalletBalance, int? CartZoneId)> LoadDeliveryHeaderAsync(
        int customerId, CancellationToken cancellationToken)
    {
        const string sql = """
    SET NOCOUNT ON;
    SELECT a.address_id, a.description, a.zone_name, a.is_active, a.zone_id
    FROM dbo.h_MyAddresses(@customer_id) a
    WHERE EXISTS (SELECT 1 FROM dbo.h_CustomerProfile(@customer_id) WHERE account_status = 'Active')
    ORDER BY a.is_active DESC, a.description, a.address_id;

    SELECT wallet_balance FROM dbo.h_CustomerProfile(@customer_id) WHERE account_status = 'Active';
    SELECT active_zone_id FROM dbo.h_CustomerProfile(@customer_id)
    WHERE active_zone_id IS NOT NULL
      AND EXISTS (SELECT 1 FROM dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id)));
    """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var addresses = new List<CustomerSavedAddress>();
        while (await reader.ReadAsync(cancellationToken))
        {
            addresses.Add(new CustomerSavedAddress(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3), reader.GetInt32(4)));
        }

        await reader.NextResultAsync(cancellationToken);
        decimal? balance = await reader.ReadAsync(cancellationToken) ? reader.GetDecimal(0) : null;
        await reader.NextResultAsync(cancellationToken);
        int? cartZoneId = await reader.ReadAsync(cancellationToken) ? reader.GetInt32(0) : null;
        return (addresses, balance, cartZoneId);
    }

    public Task<int> SelectAddressAsync(int customerId, int addressId, CancellationToken cancellationToken, bool keepCartZone) =>
        RunAddressProcedureAsync(customerId, "dbo.Change_Active_Address", cancellationToken, keepCartZone,
            new SqlParameter("@new_address_id", SqlDbType.Int) { Value = addressId });

    public Task<int> AddAddressAsync(
        int customerId, string description, int zoneId, CancellationToken cancellationToken, bool keepCartZone) =>
        RunAddressProcedureAsync(customerId, "dbo.Add_Customer_Address", cancellationToken, keepCartZone,
            new SqlParameter("@description", SqlDbType.VarChar, 150) { Value = description },
            new SqlParameter("@zone_id", SqlDbType.Int) { Value = zoneId });

    public Task<int> ChangeAddressAsync(int customerId, int addressId, string? description,
        int? zoneId, bool delete, CancellationToken cancellationToken) =>
        RunAddressProcedureAsync(customerId, "dbo.Update_Delete_Customer_Address", cancellationToken, false,
            new SqlParameter("@address_id", SqlDbType.Int) { Value = addressId },
            new SqlParameter("@description", SqlDbType.VarChar, 150) { Value = (object?)description ?? DBNull.Value },
            new SqlParameter("@zone_id", SqlDbType.Int) { Value = (object?)zoneId ?? DBNull.Value },
            new SqlParameter("@action", SqlDbType.VarChar, 20) { Value = delete ? "Delete" : "Update" });

    public Task<int> SaveCardAsync(int customerId, string number, string holder, DateOnly expiration, CancellationToken cancellationToken) =>
        RunAddressProcedureAsync(customerId, "dbo.Add_Card", cancellationToken, false,
            new SqlParameter("@card_no", SqlDbType.Char, 16) { Value = number },
            new SqlParameter("@card_holder_name", SqlDbType.VarChar, 100) { Value = holder },
            new SqlParameter("@expiration_date", SqlDbType.Date) { Value = expiration.ToDateTime(TimeOnly.MinValue) });

    public async Task<IReadOnlyList<CustomerCheckoutCard>> LoadCardsAsync(int customerId, CancellationToken token)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new SqlCommand(
            "SELECT card_id, last_four_digits, card_holder_name FROM dbo.h_MyCards(@customer_id) ORDER BY card_id", connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        await using var reader = await command.ExecuteReaderAsync(token);
        var cards = new List<CustomerCheckoutCard>();
        while (await reader.ReadAsync(token))
        {
            cards.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }
        return cards;
    }

    private async Task<int> RunAddressProcedureAsync(int customerId, string procedure,
        CancellationToken cancellationToken, bool keepCartZone, params SqlParameter[] parameters)
    {
        const string lockSql = """
    SELECT customer_id FROM dbo.h_CustomerProfile(@customer_id) WHERE account_status = 'Active';
    """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await using var check = new SqlCommand(lockSql, connection, transaction);
        check.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        if (await check.ExecuteScalarAsync(cancellationToken) is null)
        {
            return -3;
        }

        if (keepCartZone)
        {
            await using var cartZone = new SqlCommand(CartZoneSql, connection, transaction);
            cartZone.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
            if (await cartZone.ExecuteScalarAsync(cancellationToken) is int allowedZone)
            {
                var requestedZone = parameters.SingleOrDefault(parameter => parameter.ParameterName == "@zone_id")?.Value;
                if (requestedZone is null)
                {
                    const string addressZoneSql = """
    SET NOCOUNT ON;
    SELECT zone_id FROM dbo.h_MyAddresses(@customer_id)
    WHERE address_id = @address_id;
    """;
                    await using var addressZone = new SqlCommand(addressZoneSql, connection, transaction);
                    addressZone.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
                    addressZone.Parameters.Add("@address_id", SqlDbType.Int).Value =
                        parameters.Single(parameter => parameter.ParameterName == "@new_address_id").Value;
                    requestedZone = await addressZone.ExecuteScalarAsync(cancellationToken);
                }
                if (requestedZone is int zone && zone != allowedZone)
                {
                    return -20;
                }
            }
        }

        await using var command = new SqlCommand(procedure, connection, transaction)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.AddRange(parameters);
        var result = command.Parameters.Add("@return_code", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(cancellationToken);
        var code = (int)result.Value;
        if (code == 0)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return code;
    }
}
