using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Frontend.ViewModels;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

public sealed class CheckoutDatabase(IConfiguration configuration)
{
    private readonly string? connectionString = configuration.GetConnectionString("Marketplace");

    public async Task<CustomerOrderReceipt?> LoadReceiptAsync(int customerId, int orderId, CancellationToken cancellationToken)
    {
        const string sql = """
    SET NOCOUNT ON;
    SELECT o.total_amount, o.discount_amount, s.suborder_id, s.business_name, s.total_price, s.delivery_fee
    FROM dbo.My_Order_History(@customer_id) o
    CROSS APPLY dbo.h_OrderSubOrders(o.order_id) s
    WHERE o.order_id = @order_id
    ORDER BY s.suborder_id;
    """;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.Add("@order_id", SqlDbType.Int).Value = orderId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var parts = new List<CustomerOrderPart>();
        var receipt = new CustomerOrderReceipt(reader.GetDecimal(0), reader.GetDecimal(1), parts);
        do
        {
            parts.Add(new CustomerOrderPart(reader.GetInt32(2), reader.GetString(3), reader.GetDecimal(4), reader.GetDecimal(5)));
        } while (await reader.ReadAsync(cancellationToken));
        return receipt;
    }

    public async Task<CustomerCheckoutViewModel?> LoadAsync(
        int customerId, int? voucherId, CancellationToken cancellationToken, string? voucherCode = null, int? voucherCartId = null)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return await ReadReviewAsync(connection, null, customerId, voucherId, cancellationToken, voucherCode, voucherCartId);
    }

    public async Task<CustomerCheckoutResult> PlaceAsync(
        int customerId, string paymentMethod, int? cardId, int? voucherId, string reviewToken,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var review = await ReadReviewAsync(connection, transaction, customerId, voucherId, cancellationToken);
        if (review is null)
        {
            return new(-3);
        }
        if (review.CartId is not int cartId || review.Items.Count == 0)
        {
            return new(-9);
        }
        if (voucherId != review.VoucherId)
        {
            return new(-12);
        }
        if (!string.Equals(review.ReviewToken, reviewToken, StringComparison.Ordinal))
        {
            return new(-11);
        }
        if (paymentMethod == "Card" && !review.Cards.Any(card => card.Id == cardId))
        {
            return new(-7);
        }

        // Checkout_Cart returns a status. Read the customer's history in the same
        // transaction to identify the order created by this checkout.
        const string orderSql = "SELECT COALESCE(MAX(order_id), 0) FROM dbo.My_Order_History(@customer_id);";
        await using var order = new SqlCommand(orderSql, connection, transaction);
        order.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        var previousOrderId = (int)(await order.ExecuteScalarAsync(cancellationToken) ?? 0);

        await using var checkout = new SqlCommand("dbo.Checkout_Cart", connection, transaction)
        {
            CommandType = CommandType.StoredProcedure
        };
        checkout.Parameters.Add("@cart_id", SqlDbType.Int).Value = cartId;
        checkout.Parameters.Add("@voucher_id", SqlDbType.Int).Value = (object?)voucherId ?? DBNull.Value;
        checkout.Parameters.Add("@payment_method", SqlDbType.VarChar, 20).Value = paymentMethod;
        checkout.Parameters.Add("@card_id", SqlDbType.Int).Value =
            paymentMethod == "Card" ? (object?)cardId ?? DBNull.Value : DBNull.Value;
        var returnCode = checkout.Parameters.Add("@return_code", SqlDbType.Int);
        returnCode.Direction = ParameterDirection.ReturnValue;
        await checkout.ExecuteNonQueryAsync(cancellationToken);
        if (returnCode.Value is not int code || code != 0)
        {
            return new(returnCode.Value is int status ? status : -1);
        }

        if (await order.ExecuteScalarAsync(cancellationToken) is not int orderId || orderId <= previousOrderId)
        {
            return new(-1);
        }

        await transaction.CommitAsync(cancellationToken);
        return new(0, orderId);
    }

    private static async Task<CustomerCheckoutViewModel?> ReadReviewAsync(
        SqlConnection connection, SqlTransaction? transaction, int customerId, int? voucherId,
        CancellationToken cancellationToken, string? voucherCode = null, int? voucherCartId = null)
    {
        const string sql = """
    SET NOCOUNT ON;
    DECLARE @cart_id int = dbo.h_MyActiveCart(@customer_id);
    IF @voucher_cart_id IS NOT NULL AND (@cart_id IS NULL OR @cart_id <> @voucher_cart_id)
        SET @voucher_id = NULL;
    IF @voucher_code IS NOT NULL
        SET @voucher_id = (SELECT voucher_id FROM dbo.h_MyVouchers(@customer_id)
                           WHERE UPPER(promo_code) = UPPER(@voucher_code));
    SELECT @cart_id, customer.active_address_id, customer.active_address,
           COALESCE(zone.delivery_fee, 0), customer.wallet_balance, zone.zone_name
    FROM dbo.h_CustomerProfile(@customer_id) customer
    LEFT JOIN dbo.h_ZoneList zone ON zone.zone_id = customer.active_zone_id
    WHERE customer.account_status = 'Active';

    SELECT item.product_id, item.product_name, item.business_id, item.business_name,
           item.quantity, item.unit_price, item.line_total,
           CAST(CASE WHEN item.is_available = 1 AND business.status = 'Active' THEN 1 ELSE 0 END AS bit),
           CAST(CASE WHEN business.business_type = 'Pharmacy' THEN 1 ELSE 0 END AS bit), item.notes
    FROM dbo.h_CartItems(@cart_id) item
    JOIN dbo.allBusinessProfiles business ON business.business_id = item.business_id
    ORDER BY item.business_name, item.business_id, item.product_name, item.product_id;

    SELECT card_id, last_four_digits, card_holder_name
    FROM dbo.h_MyCards(@customer_id)
    WHERE expiration_date >= CAST(GETDATE() AS date)
    ORDER BY card_id;

    DECLARE @subtotal decimal(10,2) =
        (SELECT COALESCE(SUM(line_total), 0) FROM dbo.h_CartItems(@cart_id));

    SELECT voucher_id, promo_code, is_percentage, amount, expiry_date,
           dbo.Calculate_Voucher_Discount(voucher_id, @subtotal)
    FROM dbo.h_MyVouchers(@customer_id)
    ORDER BY promo_code, voucher_id;

    IF EXISTS (SELECT 1 FROM dbo.h_MyVouchers(@customer_id) WHERE voucher_id = @voucher_id)
    BEGIN
        SELECT @voucher_id, dbo.Calculate_Voucher_Discount(@voucher_id, @subtotal);
    END
    ELSE
        SELECT CAST(NULL AS int), CAST(0 AS decimal(10,2));
    """;
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@customer_id", SqlDbType.Int).Value = customerId;
        command.Parameters.Add("@voucher_id", SqlDbType.Int).Value = (object?)voucherId ?? DBNull.Value;
        command.Parameters.Add("@voucher_cart_id", SqlDbType.Int).Value = (object?)voucherCartId ?? DBNull.Value;
        command.Parameters.Add("@voucher_code", SqlDbType.VarChar, 30).Value = (object?)voucherCode ?? DBNull.Value;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        int? cartId = reader.IsDBNull(0) ? null : reader.GetInt32(0);
        int? addressId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
        var address = reader.IsDBNull(2) ? null : reader.GetString(2);
        var fee = reader.GetDecimal(3);
        var wallet = reader.GetDecimal(4);
        var deliveryZone = reader.IsDBNull(5) ? null : reader.GetString(5);

        var items = new List<CustomerCartItem>();
        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new CustomerCartItem(
                reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3),
                reader.GetInt32(4), reader.GetDecimal(5), reader.GetDecimal(6), reader.GetBoolean(7), reader.GetBoolean(8),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        }

        var cards = new List<CustomerCheckoutCard>();
        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            cards.Add(new CustomerCheckoutCard(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        var vouchers = new List<CustomerCheckoutVoucher>();
        await reader.NextResultAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            vouchers.Add(new CustomerCheckoutVoucher(reader.GetInt32(0), reader.GetString(1),
                reader.GetBoolean(2), reader.GetDecimal(3), reader.GetDateTime(4), reader.GetDecimal(5)));
        }

        await reader.NextResultAsync(cancellationToken);
        var hasVoucherResult = await reader.ReadAsync(cancellationToken);
        int? selectedVoucher = hasVoucherResult && !reader.IsDBNull(0) ? reader.GetInt32(0) : null;
        var discount = hasVoucherResult ? reader.GetDecimal(1) : 0;

        // The review token detects changes to the cart or pricing after the review was rendered.
        var snapshot = JsonSerializer.SerializeToUtf8Bytes(new
        {
            customerId,
            cartId,
            addressId,
            fee,
            selectedVoucher,
            discount,
            Items = items.OrderBy(item => item.ProductId).Select(item => new
            {
                item.ProductId, item.BusinessId, item.Quantity, item.UnitPrice, item.IsAvailable
            })
        });
        var reviewToken = Convert.ToHexString(SHA256.HashData(snapshot));

        return new CustomerCheckoutViewModel(
            cartId, address, items, fee, wallet, cards, vouchers, selectedVoucher, discount, reviewToken,
            DeliveryZone: deliveryZone);
    }
}
