using System.Data;
using Frontend.ViewModels;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

public sealed class CustomerDatabase(IConfiguration configuration)
{
    private readonly string? connectionString = configuration.GetConnectionString("Marketplace");

    public async Task<IReadOnlyList<int>> FindBusinessIdsAsync(
        int customerId, string? keyword, string? category, CancellationToken token)
    {
        const string sql = """
            SELECT business.business_id
            FROM dbo.h_CustomerProfile(@customer_id) profile
            CROSS JOIN dbo.allBusinessProfiles business
            WHERE profile.account_status = 'Active' AND business.status = 'Active'
              AND (profile.active_zone IS NULL OR business.zone_name = profile.active_zone)
              AND (@keyword IS NULL OR EXISTS (
                  SELECT 1 FROM dbo.Search_Platform(@customer_id, @keyword) match
                  WHERE match.business_id = business.business_id)
                  OR (profile.active_address_id IS NULL AND CHARINDEX(@keyword, business.business_name) > 0)
                  OR EXISTS (SELECT 1 FROM dbo.h_BusinessProducts(business.business_id) product
                             WHERE CHARINDEX(@keyword, product.product_name) > 0))
              AND (@category IS NULL OR EXISTS (
                  SELECT 1 FROM dbo.Nearby_Businesses_By_Category(profile.active_address_id, @category) match
                  WHERE match.business_id = business.business_id AND match.same_zone = 1)
                  OR (profile.active_address_id IS NULL AND EXISTS (
                      SELECT 1 FROM dbo.h_BusinessProducts(business.business_id) product
                      WHERE product.category = @category)));
            """;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.Add("@keyword", SqlDbType.VarChar, 100).Value = (object?)keyword ?? DBNull.Value;
        command.Parameters.Add("@category", SqlDbType.VarChar, 50).Value = (object?)category ?? DBNull.Value;
        await using var reader = await command.ExecuteReaderAsync(token);
        var matches = new List<int>();
        while (await reader.ReadAsync(token)) matches.Add(reader.GetInt32(0));
        return matches;
    }

    public async Task<CustomerHomeViewModel?> LoadHomeAsync(int customerId, CancellationToken cancellationToken)
    {
        const string query = """
    SELECT customer_name, active_address, wallet_balance,
           (SELECT COALESCE(SUM(quantity), 0) FROM dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id)))
    FROM dbo.h_CustomerProfile(@customer_id) WHERE account_status = 'Active';

    SELECT profile.business_id, profile.business_name, profile.business_type,
           profile.business_type, details.description, ratings.avg_rating, details.expected_delivery_time,
           CAST(CASE WHEN favorite.business_id IS NULL THEN 0 ELSE 1 END AS bit),
           (
               SELECT DISTINCT terms.name
               FROM dbo.h_BusinessProducts(profile.business_id) p
               CROSS APPLY (VALUES (p.product_name), (p.category)) terms(name)
               FOR JSON PATH
           ), COALESCE(ratings.ratings_count, 0), details.is_open_now, zone.delivery_fee, CAST(NULL AS varchar(50)),
           CAST(CASE WHEN EXISTS (
               SELECT 1 FROM dbo.Recommended_Products(@customer_id) recommended
               JOIN dbo.h_BusinessProducts(profile.business_id) product ON product.product_id = recommended.product_id
           ) THEN 1 ELSE 0 END AS bit),
           (SELECT DISTINCT p.category AS name FROM dbo.h_BusinessProducts(profile.business_id) p FOR JSON PATH)
    FROM dbo.h_CustomerProfile(@customer_id) customer
    JOIN dbo.allBusinessProfiles profile ON customer.active_zone IS NULL OR customer.active_zone = profile.zone_name
    CROSS APPLY dbo.h_BusinessDetails(profile.business_id) details
    JOIN dbo.h_ZoneList zone ON zone.zone_name = profile.zone_name
    LEFT JOIN dbo.BusinessRatingsSummary ratings ON ratings.business_id = profile.business_id
    LEFT JOIN dbo.Team136_MyFavoriteBusinesses(@customer_id) favorite ON favorite.business_id = profile.business_id
    WHERE customer.account_status = 'Active' AND profile.status = 'Active'
      AND profile.business_type IN ('Restaurant', 'Pharmacy')
    ORDER BY ratings.avg_rating DESC, profile.business_name, profile.business_id;
    """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(query, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var name = reader.GetString(0);
        var address = reader.IsDBNull(1) ? null : reader.GetString(1);
        var wallet = reader.GetDecimal(2);
        var cartQuantity = reader.GetInt32(3);
        var businesses = new List<CustomerBusiness>();
        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var categories = reader.IsDBNull(8)
                ? []
                : System.Text.Json.JsonSerializer.Deserialize<ProductCategory[]>(reader.GetString(8)) ?? [];
            businesses.Add(new CustomerBusiness(
                reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetDecimal(5),
                reader.GetInt32(6), reader.GetBoolean(7), categories.Select(category => category.name).ToArray(),
                reader.GetInt32(9), reader.GetBoolean(10), reader.GetDecimal(11),
                reader.IsDBNull(12) ? null : reader.GetString(12), reader.GetBoolean(13),
                reader.IsDBNull(14) ? [] : (System.Text.Json.JsonSerializer.Deserialize<ProductCategory[]>(reader.GetString(14)) ?? [])
                    .Select(category => category.name).ToArray()));
        }

        return new CustomerHomeViewModel(name, address, wallet, businesses, CartQuantity: cartQuantity);
    }

    public async Task<CustomerBusinessViewModel?> LoadBusinessAsync(int customerId, int businessId, CancellationToken cancellationToken)
    {
        const string query = """
    SET NOCOUNT ON;
    SELECT d.business_name, profile.business_type, d.description, d.zone_name,
           d.is_open_now, d.expected_delivery_time, d.avg_rating, customer.active_address,
           (SELECT COALESCE(SUM(quantity), 0) FROM dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id))),
           d.opening_hour, d.closing_hour,
           CAST(CASE WHEN favorite.business_id IS NULL THEN 0 ELSE 1 END AS bit),
           CAST(NULL AS varchar(50)), CAST(NULL AS varchar(50)), zone.delivery_fee
    FROM dbo.h_BusinessDetails(@business_id) d
    JOIN dbo.allBusinessProfiles profile ON profile.business_id = d.business_id
    LEFT JOIN dbo.h_ZoneList zone ON zone.zone_name = d.zone_name
    LEFT JOIN dbo.Team136_MyFavoriteBusinesses(@customer_id) favorite ON favorite.business_id = d.business_id
    CROSS JOIN dbo.h_CustomerProfile(@customer_id) customer
    WHERE d.status = 'Active' AND profile.business_type IN ('Restaurant', 'Pharmacy')
      AND customer.account_status = 'Active'
      AND (customer.active_zone_id IS NULL OR customer.active_zone_id = zone.zone_id);

    SELECT p.product_id, p.product_name, p.description, p.category, p.price, p.final_price,
           COALESCE(item.quantity, 0),
           CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.My_Favorites(@customer_id) f WHERE f.product_id = p.product_id) THEN 1 ELSE 0 END AS bit),
           CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.Recommended_Products(@customer_id) r WHERE r.product_id = p.product_id) THEN 1 ELSE 0 END AS bit)
    FROM dbo.h_BusinessProducts(@business_id) p
    LEFT JOIN dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id)) item ON item.product_id = p.product_id
    ORDER BY p.category, p.product_name, p.product_id;
    """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(query, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.Add("@business_id", SqlDbType.Int).Value = businessId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var products = new List<CustomerProduct>();
        var business = new CustomerBusinessViewModel(
            businessId, reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetString(3), reader.GetBoolean(4), reader.GetInt32(5),
            reader.IsDBNull(6) ? null : reader.GetDecimal(6), products,
            reader.IsDBNull(7) ? null : reader.GetString(7), reader.GetInt32(8),
            reader.GetTimeSpan(9), reader.GetTimeSpan(10), reader.GetBoolean(11),
            reader.IsDBNull(12) ? null : reader.GetString(12), reader.IsDBNull(13) ? null : reader.GetString(13),
            reader.IsDBNull(14) ? null : reader.GetDecimal(14));

        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            products.Add(new CustomerProduct(reader.GetInt32(0), reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetString(3),
                reader.GetDecimal(4), reader.GetDecimal(5), reader.GetInt32(6), reader.GetBoolean(7), reader.GetBoolean(8)));
        }

        return business;
    }

    public async Task<CustomerCartViewModel?> LoadCartAsync(int customerId, CancellationToken cancellationToken)
    {
        const string query = """
    SET NOCOUNT ON;
    SELECT customer.active_address, item.product_id, item.product_name, item.business_id, item.business_name,
           item.quantity, item.unit_price, item.line_total,
           CAST(CASE WHEN item.is_available = 1 AND business.status = 'Active' THEN 1 ELSE 0 END AS bit),
           CAST(CASE WHEN business.business_type = 'Pharmacy' THEN 1 ELSE 0 END AS bit), item.notes
    FROM dbo.h_CustomerProfile(@customer_id) customer
    OUTER APPLY dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id)) item
    LEFT JOIN dbo.allBusinessProfiles business ON business.business_id = item.business_id
    WHERE customer.account_status = 'Active'
    ORDER BY item.business_name, item.business_id, item.product_name, item.product_id;
    """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(query, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var address = reader.IsDBNull(0) ? null : reader.GetString(0);
        var items = new List<CustomerCartItem>();
        do
        {
            if (!reader.IsDBNull(1))
            {
                items.Add(new CustomerCartItem(
                    reader.GetInt32(1), reader.GetString(2), reader.GetInt32(3), reader.GetString(4),
                    reader.GetInt32(5), reader.GetDecimal(6), reader.GetDecimal(7), reader.GetBoolean(8), reader.GetBoolean(9),
                    reader.IsDBNull(10) ? null : reader.GetString(10)));
            }
        } while (await reader.ReadAsync(cancellationToken));

        return new CustomerCartViewModel(address, items);
    }

    public async Task<bool> SaveCartNoteAsync(int customerId, int productId, string? note, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var cart = await ReadActiveCartAsync(connection, transaction, customerId, cancellationToken);
        if (cart?.Id is not int cartId) return false;
        var item = await ReadCartItemAsync(connection, transaction, cartId, productId, cancellationToken);
        if (item is null) return false;

        var result = await RemoveCartProductAsync(connection, transaction, cartId, productId, cancellationToken);
        if (result != 0) return false;
        result = await AddCartProductAsync(connection, transaction, cartId, productId, item.Value.Quantity, note, cancellationToken);
        if (result != 0) return false;
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<int> UpdateCartItemAsync(
        int customerId, int productId, int? previousQuantity, int? quantity, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var cart = await ReadActiveCartAsync(connection, transaction, customerId, cancellationToken);
        if (cart is null) return -3;
        if (cart.Value.Id is not int cartId) return -1;

        int result;
        if (quantity is null)
        {
            result = await RemoveCartProductAsync(connection, transaction, cartId, productId, cancellationToken);
        }
        else
        {
            var item = await ReadCartItemAsync(connection, transaction, cartId, productId, cancellationToken);
            if (item is not { } current) return -1;
            if (current.Quantity != previousQuantity) return -11;
            if (quantity < 1) return -13;
            if (quantity > 10) return -6;
            if (quantity == current.Quantity) return 0;

            if (quantity > current.Quantity)
            {
                result = await AddCartProductAsync(connection, transaction, cartId, productId,
                    quantity.Value - current.Quantity, null, cancellationToken);
            }
            else
            {
                result = await RemoveCartProductAsync(connection, transaction, cartId, productId, cancellationToken);
                if (result == 0)
                {
                    result = await AddCartProductAsync(connection, transaction, cartId, productId,
                        quantity.Value, current.Notes, cancellationToken);
                }
            }
        }

        if (result == 0) await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<int> AddToCartAsync(
        int customerId, int businessId, int productId, int quantity, string? notes, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var cart = await ReadActiveCartAsync(connection, transaction, customerId, cancellationToken);
        if (cart?.Zone is not int zoneId) return -10;

        const string productSql = """
            SELECT zone.zone_id
            FROM dbo.h_BusinessProducts(@business_id) product
            CROSS JOIN dbo.h_BusinessDetails(@business_id) business
            JOIN dbo.h_ZoneList zone ON zone.zone_name = business.zone_name
            WHERE product.product_id = @product_id;
            """;
        await using var product = new SqlCommand(productSql, connection, transaction);
        product.Parameters.Add("@business_id", SqlDbType.Int).Value = businessId;
        product.Parameters.Add("@product_id", SqlDbType.Int).Value = productId;
        if (await product.ExecuteScalarAsync(cancellationToken) is not int businessZone) return -4;
        if (businessZone != zoneId) return -5;

        var cartId = cart.Value.Id;
        if (cartId is null)
        {
            var created = await MarketplaceProcedure.ExecuteAsync(connection, transaction, "dbo.Create_Cart", cancellationToken,
                MarketplaceProcedure.Parameter("@customer_id", SqlDbType.Int, customerId));
            if (created != 0) return created;
            cartId = (await ReadActiveCartAsync(connection, transaction, customerId, cancellationToken))?.Id;
        }
        if (cartId is null) return -1;

        var result = await AddCartProductAsync(connection, transaction, cartId.Value, productId, quantity, notes, cancellationToken);
        if (result == 0) await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private static async Task<(int? Id, int? Zone)?> ReadActiveCartAsync(
        SqlConnection connection, SqlTransaction transaction, int customerId, CancellationToken token)
    {
        const string sql = """
            SELECT dbo.h_MyActiveCart(@customer_id), active_zone_id
            FROM dbo.h_CustomerProfile(@customer_id)
            WHERE account_status = 'Active';
            """;
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) return null;
        return (reader.IsDBNull(0) ? null : reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetInt32(1));
    }

    private static async Task<(int Quantity, string? Notes)?> ReadCartItemAsync(
        SqlConnection connection, SqlTransaction transaction, int cartId, int productId, CancellationToken token)
    {
        const string sql = "SELECT quantity, notes FROM dbo.h_CartItems(@cart_id) WHERE product_id = @product_id;";
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@cart_id", SqlDbType.Int).Value = cartId;
        command.Parameters.Add("@product_id", SqlDbType.Int).Value = productId;
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) return null;
        return (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1));
    }

    private static Task<int> AddCartProductAsync(SqlConnection connection, SqlTransaction transaction,
        int cartId, int productId, int quantity, string? notes, CancellationToken token) =>
        MarketplaceProcedure.ExecuteAsync(connection, transaction, "dbo.Add_To_Cart", token,
            MarketplaceProcedure.Parameter("@cart_id", SqlDbType.Int, cartId),
            MarketplaceProcedure.Parameter("@product_id", SqlDbType.Int, productId),
            MarketplaceProcedure.Parameter("@quantity", SqlDbType.Int, quantity),
            MarketplaceProcedure.Parameter("@notes", SqlDbType.VarChar, notes, 255));

    private static Task<int> RemoveCartProductAsync(SqlConnection connection, SqlTransaction transaction,
        int cartId, int productId, CancellationToken token) =>
        MarketplaceProcedure.ExecuteAsync(connection, transaction, "dbo.Remove_From_Cart", token,
            MarketplaceProcedure.Parameter("@cart_id", SqlDbType.Int, cartId),
            MarketplaceProcedure.Parameter("@product_id", SqlDbType.Int, productId));

    public async Task<bool?> ToggleBusinessFavoriteAsync(int customerId, int businessId, CancellationToken token)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, token);
        const string checkSql = """
            SELECT 1
            FROM dbo.h_CustomerProfile(@customer_id) customer
            JOIN dbo.allBusinessProfiles business ON business.business_id = @business_id
            WHERE customer.account_status = 'Active'
              AND ((business.status = 'Active' AND (customer.active_zone IS NULL OR customer.active_zone = business.zone_name))
                   OR EXISTS (SELECT 1 FROM dbo.Team136_MyFavoriteBusinesses(@customer_id) WHERE business_id = @business_id));
            """;
        await using var check = new SqlCommand(checkSql, connection, transaction);
        check.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        check.Parameters.Add("@business_id", SqlDbType.Int).Value = businessId;
        if (await check.ExecuteScalarAsync(token) is null) return null;

        var result = await MarketplaceProcedure.ExecuteAsync(connection, transaction, "dbo.Toggle_Favorite", token,
            MarketplaceProcedure.Parameter("@customer_id", SqlDbType.Int, customerId),
            MarketplaceProcedure.Parameter("@item_id", SqlDbType.Int, businessId),
            MarketplaceProcedure.Parameter("@item_type", SqlDbType.VarChar, "Business", 20));
        if (result != 0) return null;

        const string stateSql = """
            SELECT 1 FROM dbo.Team136_MyFavoriteBusinesses(@customer_id) WHERE business_id = @business_id;
            """;
        await using var state = new SqlCommand(stateSql, connection, transaction);
        state.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        state.Parameters.Add("@business_id", SqlDbType.Int).Value = businessId;
        var isFavorite = await state.ExecuteScalarAsync(token) is not null;
        await transaction.CommitAsync(token);
        return isFavorite;
    }

    public async Task<bool> ToggleFavoriteAsync(int customerId, int itemId, CancellationToken cancellationToken, string itemType)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("dbo.Toggle_Favorite", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.Add("@item_id", SqlDbType.Int).Value = itemId;
        command.Parameters.Add("@item_type", SqlDbType.VarChar, 20).Value = itemType;
        var result = command.Parameters.Add("@return_code", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        await command.ExecuteNonQueryAsync(cancellationToken);
        return (int)result.Value == 0;
    }

    private sealed record ProductCategory(string name);
}
