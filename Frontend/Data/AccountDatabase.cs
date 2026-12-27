using System.Data;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

public sealed class AccountDatabase(IConfiguration configuration)
{
    private readonly string? connectionString = configuration.GetConnectionString("Marketplace");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(connectionString);

    public async Task<bool> ChangePasswordAsync(int userId, bool isRider, string currentPassword, string newPassword,
        string repeatedPassword, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var profileSql = isRider
            ? "SELECT 1 FROM dbo.h_RiderProfile(@user_id) WHERE account_status = 'Active';"
            : "SELECT 1 FROM dbo.h_CustomerProfile(@user_id) WHERE account_status = 'Active';";
        await using var profile = new SqlCommand(profileSql, connection, transaction);
        profile.Parameters.Add("@user_id", SqlDbType.Int).Value = userId;
        if (await profile.ExecuteScalarAsync(cancellationToken) is null) return false;

        await using var command = new SqlCommand("dbo.Change_Password", connection, transaction)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add("@user_id", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@old_password", SqlDbType.VarChar, 30).Value = currentPassword;
        command.Parameters.Add("@new_password", SqlDbType.VarChar, 30).Value = newPassword;
        command.Parameters.Add("@new_password_repeat", SqlDbType.VarChar, 30).Value = repeatedPassword;
        var success = command.Parameters.Add("@success", SqlDbType.Bit);
        success.Direction = ParameterDirection.Output;
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return success.Value is true;
    }

    public async Task<IReadOnlyList<AccountZone>> GetZonesAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            "SELECT zone_id, zone_name FROM dbo.h_ZoneList ORDER BY zone_name, zone_id", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var zones = new List<AccountZone>();
        while (await reader.ReadAsync(cancellationToken))
        {
            zones.Add(new AccountZone(reader.GetInt32(0), reader.GetString(1)));
        }

        return zones;
    }

    public async Task<AccountIdentity?> AuthenticateAsync(
        string username, string password, bool admin, CancellationToken cancellationToken)
    {
        const string adminLookup = """
    SET NOCOUNT ON;
    SELECT dbo.h_GetUserId(@username), 'admin', CAST(0 AS bit)
    WHERE dbo.AdminLoginValidation(@username, @password) = 1
    """;
        const string accountLookup = """
    SET NOCOUNT ON;
    SELECT dbo.h_GetUserId(@username), verified.role, verified.blacklisted
    FROM (
        SELECT 'customer' AS role, CAST(0 AS bit) AS blacklisted WHERE dbo.CustomerLoginValidation(@username, @password) = 1
        UNION ALL
        SELECT 'partner', CAST(0 AS bit) WHERE dbo.PartnerLoginValidation(@username, @password) = 1
        UNION ALL
        SELECT 'rider', CAST(0 AS bit) WHERE dbo.RiderLoginValidation(@username, @password) = 1
    ) AS verified
    """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(admin ? adminLookup : accountLookup, connection);
        AddText(command, "@username", 30, username);
        AddText(command, "@password", 30, password);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || reader.IsDBNull(0))
        {
            return null;
        }

        var account = new AccountIdentity(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2));
        return await reader.ReadAsync(cancellationToken) ? null : account;
    }

    public async Task<CustomerAccess?> GetCustomerAccessAsync(int userId, CancellationToken cancellationToken)
    {
        const string sql = """
    SET NOCOUNT ON;
    SELECT profile.account_status, b.reason
    FROM dbo.h_CustomerProfile(@user_id) profile
    LEFT JOIN dbo.h_BlacklistedCustomers b ON b.customer_id = profile.customer_id;
    """;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@user_id", SqlDbType.Int).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new CustomerAccess(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1))
            : null;
    }

    public async Task<int> RegisterAsync(AccountRegistration account, CancellationToken cancellationToken)
    {
        var procedure = account.Role switch
        {
            "customer" => "dbo.Customer_Register",
            "partner" => "dbo.Partner_Register",
            "rider" => "dbo.Rider_Register",
            _ => throw new ArgumentOutOfRangeException(nameof(account))
        };

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new SqlCommand(procedure, connection, transaction)
        {
            CommandType = CommandType.StoredProcedure
        };

        AddText(command, "@first_name", 30, account.FirstName);
        AddText(command, "@middle_name", 30, account.MiddleName);
        AddText(command, "@last_name", 30, account.LastName);
        AddText(command, "@username", 30, account.Username);
        AddText(command, "@password", 30, account.Password);
        AddText(command, "@email", 100, account.Email);
        command.Parameters.Add("@phone", SqlDbType.Char, 11).Value = account.Phone;
        command.Parameters.Add("@dob", SqlDbType.Date).Value = account.DateOfBirth.ToDateTime(TimeOnly.MinValue);

        if (account.Role == "rider")
        {
            AddText(command, "@vehicle_type", 30, account.VehicleType);
            AddText(command, "@plate_no", 15, account.PlateNumber);
            AddText(command, "@license_no", 20, account.LicenseNumber);
            command.Parameters.Add("@zone_id", SqlDbType.Int).Value = (object?)account.ZoneId ?? DBNull.Value;
        }

        var result = command.Parameters.Add("@return_code", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(cancellationToken);
        var returnCode = (int)result.Value;
        if (returnCode == 0)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return returnCode;
    }

    private static void AddText(SqlCommand command, string name, int size, string? value)
    {
        command.Parameters.Add(name, SqlDbType.VarChar, size).Value = (object?)value ?? DBNull.Value;
    }
}

public sealed record AccountZone(int Id, string Name);
public sealed record AccountIdentity(int UserId, string Role, bool IsBlacklisted);
public sealed record CustomerAccess(string Status, string? Reason);
public sealed record AccountRegistration(
    string Role, string FirstName, string? MiddleName, string LastName, string Username, string Password, string Email,
    string Phone, DateOnly DateOfBirth, string? VehicleType, string? PlateNumber, string? LicenseNumber, int? ZoneId);
