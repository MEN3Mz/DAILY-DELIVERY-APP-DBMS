using System.Data;
using static Frontend.Data.MarketplaceProcedure;
using Frontend.ViewModels;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

public sealed class CustomerPortalDatabase(IConfiguration configuration)
{
    public async Task<CustomerPortalViewModel?> LoadAsync(int customerId, string section, CancellationToken cancellationToken,
        int? orderId = null)
    {
        const string sql = """
    SELECT customer_name, active_address, COALESCE(
        (SELECT SUM(quantity) FROM dbo.h_CartItems(dbo.h_MyActiveCart(@customer_id))), 0)
    FROM dbo.h_CustomerProfile(@customer_id) WHERE account_status = 'Active';

    IF @section IN ('My account', 'Vouchers')
        SELECT list.customer_name, list.username, list.email, profile.wallet_balance
        FROM dbo.h_CustomerProfile(@customer_id) profile
        JOIN dbo.h_CustomerList list ON list.customer_id = profile.customer_id
        WHERE profile.account_status = 'Active';

    IF @section = 'Orders'
        SELECT o.order_id, o.order_date, o.status, o.total_amount, s.business_name, s.status, s.rider_name,
               s.assigned_at, s.picked_up_at, s.delivered_at, s.expected_delivery_time,
               s.suborder_id, z.avg_tracking_time, s.has_feedback, s.rider_rating,
               CASE WHEN o.payment_method IS NULL THEN CAST(0 AS decimal(10,2))
                    ELSE o.total_amount - COALESCE(o.refunded_amount, 0) END,
               o.payment_method, CAST(NULL AS varchar(150)), o.zone_name, o.discount_amount, s.total_price,
               s.delivery_fee, zone.zone_id
        FROM dbo.My_Order_History(@customer_id) o
        OUTER APPLY dbo.h_OrderSubOrders(o.order_id) s
        JOIN dbo.h_ZoneList zone ON zone.zone_name = o.zone_name
        LEFT JOIN dbo.ZoneDeliveryPerformance z ON z.zone_id = zone.zone_id
        WHERE @order_id IS NULL OR o.order_id = @order_id
        ORDER BY o.order_date DESC, o.order_id DESC, s.suborder_id;

    IF @section = 'Favourites'
    BEGIN
        SELECT p.product_name, b.business_name, b.business_id, 1 AS is_orderable,
               CAST(0 AS bit) AS recommended, p.product_id, p.final_price,
               CAST(CASE WHEN b.business_type = 'Pharmacy' THEN 1 ELSE 0 END AS bit), CAST(1 AS bit)
        FROM dbo.h_CustomerProfile(@customer_id) profile
        JOIN dbo.allBusinessProfiles b ON profile.active_zone IS NULL OR profile.active_zone = b.zone_name
        CROSS APPLY dbo.h_BusinessProducts(b.business_id) p
        JOIN dbo.My_Favorites(@customer_id) f ON f.product_id = p.product_id
        UNION ALL
        SELECT r.product_name, b.business_name, b.business_id, 1, CAST(1 AS bit), r.product_id, r.final_price,
               CAST(CASE WHEN b.business_type = 'Pharmacy' THEN 1 ELSE 0 END AS bit),
               CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.My_Favorites(@customer_id) f WHERE f.product_id = r.product_id) THEN 1 ELSE 0 END AS bit)
        FROM dbo.h_CustomerProfile(@customer_id) profile
        JOIN dbo.allBusinessProfiles b ON b.zone_name = profile.active_zone
        CROSS APPLY dbo.h_BusinessProducts(b.business_id) p
        JOIN dbo.Recommended_Products(@customer_id) r ON r.product_id = p.product_id
        ORDER BY recommended, business_name, product_name;
    END;
    """;
        await using var connection = new SqlConnection(configuration.GetConnectionString("Marketplace"));
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.Add("@section", SqlDbType.VarChar, 20).Value = section;
        command.Parameters.Add("@order_id", SqlDbType.Int).Value = (object?)orderId ?? DBNull.Value;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var name = reader.GetString(0);
        var address = reader.IsDBNull(1) ? null : reader.GetString(1);
        var quantity = reader.GetInt32(2);
        CustomerPersonalInformation? profile = null;
        if (section is "My account" or "Vouchers")
        {
            if (!await reader.NextResultAsync(cancellationToken) || !await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            profile = new CustomerPersonalInformation(reader.GetString(0), reader.GetString(1), reader.GetString(2), [], reader.GetDecimal(3));
        }

        var orders = new Dictionary<int, CustomerPortalOrder>();
        var products = new List<CustomerPortalProduct>();

        if (await reader.NextResultAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                if (section == "Favourites")
                {
                    products.Add(new(reader.GetString(0), reader.GetString(1), reader.GetInt32(2),
                        reader.GetInt32(3) == 1, reader.GetBoolean(4), reader.GetInt32(5), reader.GetDecimal(6),
                        reader.GetBoolean(7), reader.GetBoolean(8)));
                    continue;
                }

                var id = reader.GetInt32(0);
                if (!orders.TryGetValue(id, out var order))
                {
                    order = new CustomerPortalOrder(id, reader.GetDateTime(1), reader.GetString(2), reader.GetDecimal(3), [],
                        reader.GetDecimal(15), reader.IsDBNull(16) ? null : reader.GetString(16),
                        reader.IsDBNull(17) ? null : reader.GetString(17), reader.GetString(18), reader.GetDecimal(19), reader.GetInt32(22));
                    orders.Add(id, order);
                }
                if (!reader.IsDBNull(4))
                {
                    order.Deliveries.Add(new(reader.GetInt32(11), reader.GetString(4), reader.GetString(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6), ReadDate(reader, 7), ReadDate(reader, 8), ReadDate(reader, 9),
                        reader.GetInt32(10), reader.IsDBNull(12) ? null : reader.GetDecimal(12), reader.GetInt32(13) == 1,
                        reader.IsDBNull(14) ? null : reader.GetInt32(14), reader.GetDecimal(20), reader.GetDecimal(21)));
                }
            }
        }

        return new CustomerPortalViewModel(section, name, address, quantity, orders.Values.ToArray(), [])
        {
            Products = products, PersonalInformation = profile
        };
    }

    public async Task<int> RunOrderActionAsync(int customerId, int orderId, int? suborderId, string action,
        int? addressId, decimal? refund, int? rating, string? headline, string? description, CancellationToken cancellationToken)
    {
        const string checkSql = """
            SELECT CASE
                WHEN NOT EXISTS (SELECT 1 FROM dbo.h_CustomerProfile(@customer_id) WHERE account_status = 'Active')
                     OR NOT EXISTS (SELECT 1 FROM dbo.My_Order_History(@customer_id) WHERE order_id = @order_id)
                    THEN -3
                WHEN @action IN ('Feedback', 'Rider') AND NOT EXISTS (
                    SELECT 1 FROM dbo.h_OrderSubOrders(@order_id) WHERE suborder_id = @suborder_id)
                    THEN -3
                WHEN @action = 'Cancel' AND (@refund IS NULL OR @refund <> COALESCE(
                    (SELECT total_amount - COALESCE(refunded_amount, 0)
                     FROM dbo.My_Order_History(@customer_id) WHERE order_id = @order_id AND payment_method IS NOT NULL), 0))
                    THEN -11
                WHEN @action = 'Reorder' AND NOT EXISTS (
                    SELECT 1 FROM dbo.h_MyAddresses(@customer_id) a
                    JOIN dbo.My_Order_History(@customer_id) o ON o.zone_name = a.zone_name
                    WHERE o.order_id = @order_id AND o.status IN ('Delivered', 'Cancelled')
                          AND a.address_id = @address_id)
                    THEN -4
                ELSE 0
            END;
            """;
        await using var connection = new SqlConnection(configuration.GetConnectionString("Marketplace"));
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await using var check = new SqlCommand(checkSql, connection, transaction);
        check.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        check.Parameters.Add("@order_id", SqlDbType.Int).Value = orderId;
        check.Parameters.Add("@suborder_id", SqlDbType.Int).Value = (object?)suborderId ?? DBNull.Value;
        check.Parameters.Add("@action", SqlDbType.VarChar, 20).Value = action;
        check.Parameters.Add("@address_id", SqlDbType.Int).Value = (object?)addressId ?? DBNull.Value;
        var amount = check.Parameters.Add("@refund", SqlDbType.Decimal);
        amount.Precision = 10;
        amount.Scale = 2;
        amount.Value = (object?)refund ?? DBNull.Value;
        var status = (int)(await check.ExecuteScalarAsync(cancellationToken) ?? -3);
        if (status != 0) return status;

        Task<int> Run(string procedure, params SqlParameter[] parameters) =>
            MarketplaceProcedure.ExecuteAsync(connection, transaction, procedure, cancellationToken, parameters);

        var result = action switch
        {
            "Cancel" => await Run("dbo.Cancel_Order", Parameter("@order_id", SqlDbType.Int, orderId)),
            "Reorder" => await Run("dbo.Reorder", Parameter("@order_id", SqlDbType.Int, orderId),
                Parameter("@address_id", SqlDbType.Int, addressId)),
            "Feedback" => await Run("dbo.Submit_Feedback", Parameter("@suborder_id", SqlDbType.Int, suborderId),
                Parameter("@headline", SqlDbType.VarChar, headline, 100),
                Parameter("@description", SqlDbType.VarChar, description, 500),
                Parameter("@rating", SqlDbType.Int, rating)),
            "Rider" => await Run("dbo.Rate_Rider", Parameter("@suborder_id", SqlDbType.Int, suborderId),
                Parameter("@rider_rating", SqlDbType.Int, rating)),
            _ => -1
        };

        if (result == 0) await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private static DateTime? ReadDate(SqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
}
