using System.Data;
using static Frontend.Data.MarketplaceProcedure;
using System.Globalization;
using Frontend.ViewModels;
using Microsoft.Data.SqlClient;

namespace Frontend.Data;

public sealed class ManagementDatabase(IConfiguration configuration)
{
    private readonly string? connectionString = configuration.GetConnectionString("Marketplace");

    public static IReadOnlyList<(string Slug, string Title, string? Actions)> AdminSections { get; } =
    [
        ("approvals", "Pending business approvals", "Approval"),
        ("order-reconciliation", "Order reconciliation", null),
        ("revenue", "Revenue analytics", null),
        ("zone-comparison", "Zone comparison", null),
        ("rider-performance", "Rider performance", null),
        ("businesses", "Business directory", "BusinessAdmin"),
        ("platform-health", "Platform health", null),
        ("zones", "Zones and delivery fees", "Zones"),
        ("admin-accounts", "Admin accounts", "Admins"),
        ("customers", "Customers and blacklisting", "Customers"),
        ("vouchers", "Active vouchers", null),
        ("zone-orders", "Zone orders in the selected period", null),
        ("top-riders", "Top riders in the selected period", null),
        ("top-products", "Top selling products", null)
    ];

    public static IReadOnlyList<(string Title, string Icon, string[] Pages)> AdminGroups { get; } =
    [
        ("Platform overview", "dashboard", ["", "revenue", "order-reconciliation"]),
        ("Partners & businesses", "store", ["businesses", "approvals", "top-products"]),
        ("Customers", "profile-user", ["customers", "vouchers"]),
        ("Riders", "scooter", ["rider-performance"]),
        ("Zones", "pin", ["zones"]),
        ("Admins", "shield", ["admin-accounts"])
    ];

    public static string AdminPageFor(string slug) => slug switch
    {
        "top-riders" => "rider-performance",
        "zone-comparison" or "zone-orders" => "zones",
        _ => slug
    };

    public static bool CanOpenAdminPage(string? slug, bool isSuperAdmin) =>
        isSuperAdmin || slug != "admin-accounts";

    private const string Admin = """
    SET NOCOUNT ON;
    DECLARE @zone int = (SELECT zone_id FROM dbo.h_AdminProfile(@id)), @all bit = dbo.h_IsSuperAdmin(@id);
    DECLARE @today date = CAST(GETDATE() AS date);
    DECLARE @summary_only bit = @admin_overview;
    DECLARE @metrics_from date = CASE WHEN @summary_only = 1 THEN CAST(GETDATE() AS date) ELSE @from END,
            @metrics_to date = CASE WHEN @summary_only = 1 THEN CAST(GETDATE() AS date) ELSE @to END;
    SELECT admin_name, CONCAT(role, COALESCE(' · ' + zone_name, '')), CAST(NULL AS bit)
    FROM dbo.h_AdminProfile(@id);

    SELECT
        (SELECT COALESCE(SUM(report.number_of_orders), 0)
         FROM dbo.h_ZoneList zone CROSS APPLY dbo.ZoneOrderReport(zone.zone_id, @metrics_from, @metrics_to) report
         WHERE @all = 1 OR zone.zone_id = @zone),
        (SELECT COALESCE(SUM(report.platform_commission), 0)
         FROM dbo.h_ZoneList zone CROSS APPLY dbo.ZoneOrderReport(zone.zone_id, @metrics_from, @metrics_to) report
         WHERE @all = 1 OR zone.zone_id = @zone),
        (SELECT COALESCE(SUM(business_count), 0) FROM dbo.BusinessesPerZone WHERE @all = 1 OR zone_id = @zone),
        CASE WHEN @all = 1 THEN (SELECT available_riders FROM dbo.Platform_Health_Snapshot())
             ELSE (SELECT COUNT(*) FROM dbo.RiderPerformanceSummary summary
                   CROSS APPLY dbo.h_RiderProfile(summary.rider_id) rider
                   WHERE rider.account_status = 'Active' AND rider.is_available = 1
                     AND rider.zone_name = (SELECT zone_name FROM dbo.h_ZoneList WHERE zone_id = @zone)) END,
        (SELECT COUNT(*) FROM dbo.Team136_ReconciliationByZone() WHERE @all = 1 OR zone_id = @zone),
        CASE WHEN @summary_only = 1 AND @all = 1 THEN (SELECT avg_delivery_time_today FROM dbo.Platform_Health_Snapshot())
             WHEN @summary_only = 1 THEN (SELECT avg_tracking_time FROM dbo.Team136_ZoneDeliveryPeriod(@zone, @today, @today)) END,
        CASE WHEN @summary_only = 1 AND @all = 1 THEN (SELECT low_ratings_today FROM dbo.Platform_Health_Snapshot())
             WHEN @summary_only = 1 THEN (SELECT low_ratings FROM dbo.Team136_ZoneLowRatings(@zone, @today)) END;

    SELECT p.business_id AS [ID], p.business_name AS [Business], p.business_type AS [Type], p.zone_name AS [Zone],
           p.partner_name AS [Partner], 'Pending' AS [Status]
    FROM dbo.PendingBusinessApprovals p
    WHERE dbo.h_AdminCanManageBusiness(@id, p.business_id) = 1
    ORDER BY p.business_name;

    IF @summary_only = 1
    BEGIN
        SELECT b.business_name AS [Business], b.zone_name AS [Zone],
               rating.two_star AS [2-star reviews], rating.one_star AS [1-star reviews]
        FROM dbo.allBusinessProfiles b
        CROSS APPLY dbo.BusinessFeedbackOverview(b.business_id) rating
        WHERE dbo.h_AdminCanManageBusiness(@id, b.business_id) = 1
          AND COALESCE(rating.two_star, 0) + COALESCE(rating.one_star, 0) > 0
        ORDER BY COALESCE(rating.two_star, 0) + COALESCE(rating.one_star, 0) DESC, b.business_name;
        RETURN;
    END;

    SELECT x.order_id AS [Order], expected_total AS [Expected total], order_total AS [Order total], payment_amount AS [Payment]
    FROM dbo.Team136_ReconciliationByZone() x
    WHERE @all = 1 OR x.zone_id = @zone ORDER BY x.order_id DESC;
    DECLARE @revenue TABLE (
        work_date date, zone_name varchar(50), business_type varchar(20), suborders int,
        gross_sales decimal(38,2), delivery_fees decimal(38,2), commission decimal(38,2)
    );
    ;WITH report_days AS (
        SELECT @from AS work_date WHERE @from <= @to
        UNION ALL
        SELECT DATEADD(day, 1, work_date) FROM report_days WHERE work_date < @to
    )
    INSERT INTO @revenue (work_date, zone_name, business_type, suborders, gross_sales, delivery_fees, commission)
    SELECT days.work_date, r.zone_name, r.business_type, r.number_of_suborders, r.gross_sales, r.delivery_fees, r.platform_commission
    FROM report_days days
    CROSS APPLY dbo.Daily_Revenue_Report(days.work_date) r
    WHERE (@all = 1 OR r.zone_name = (SELECT zone_name FROM dbo.h_ZoneList WHERE zone_id = @zone))
      AND (@revenue_zone_id IS NULL OR r.zone_name = (SELECT zone_name FROM dbo.h_ZoneList WHERE zone_id = @revenue_zone_id))
      AND (@revenue_business_type IS NULL OR r.business_type = @revenue_business_type)
    OPTION (MAXRECURSION 0);

    SELECT zone_name AS [Zone], business_type AS [Type], SUM(suborders) AS [Suborders],
           SUM(gross_sales) AS [Gross sales], SUM(delivery_fees) AS [Delivery fees], SUM(commission) AS [Commission]
    FROM @revenue
    GROUP BY zone_name, business_type ORDER BY zone_name, business_type;
    SELECT z.zone_name AS [Zone], b.business_count AS [Active businesses today],
           r.number_of_orders AS [Orders], r.platform_commission AS [Commission],
           delivery.delivery_count AS [Deliveries in period], delivery.avg_tracking_time AS [Average minutes in period],
           z.avg_tracking_time AS [All-time average minutes],
           (SELECT COUNT(*) FROM dbo.allBusinessProfiles business
            WHERE business.zone_name = z.zone_name AND EXISTS (
                SELECT 1 FROM dbo.BusinessSalesReport(business.business_id, @from, @to) sales
                WHERE sales.units_sold > 0)) AS [Businesses with sales in period]
    FROM dbo.ZoneDeliveryPerformance z
    JOIN dbo.BusinessesPerZone b ON b.zone_id = z.zone_id
    CROSS APPLY dbo.ZoneOrderReport(z.zone_id, @from, @to) r
    CROSS APPLY dbo.Team136_ZoneDeliveryPeriod(z.zone_id, @from, @to) delivery
    WHERE @all = 1 OR z.zone_id = @zone
    ORDER BY r.number_of_orders DESC, z.zone_name;
    SELECT rider_name AS [Rider], zone_name AS [Zone], completed_deliveries AS [Completed], avg_rating AS [Rating]
    FROM dbo.RiderPerformanceSummary WHERE @all = 1 OR zone_name = (SELECT zone_name FROM dbo.h_ZoneList WHERE zone_id = @zone)
    ORDER BY completed_deliveries DESC, rider_name;
    SELECT allProfiles.business_id AS [ID], allProfiles.business_name AS [Business],
           allProfiles.business_type AS [Type], allProfiles.zone_name AS [Zone], allProfiles.status AS [Status],
           ratings.avg_rating AS [Average rating], COALESCE(ratings.ratings_count, 0) AS [Reviews]
    FROM dbo.allBusinessProfiles allProfiles
    LEFT JOIN dbo.BusinessRatingsSummary ratings ON ratings.business_id = allProfiles.business_id
    WHERE dbo.h_AdminCanManageBusiness(@id, allProfiles.business_id) = 1
    ORDER BY allProfiles.business_name;
    SELECT active_businesses AS [Active businesses], available_riders AS [Available riders], orders_today AS [Orders today],
           avg_delivery_time_today AS [Average minutes today], low_ratings_today AS [Low ratings today]
    FROM dbo.Platform_Health_Snapshot() WHERE @all = 1;
    SELECT zone_id AS [ID], zone_name AS [Zone], delivery_fee AS [Fee · EGP]
    FROM dbo.h_ZoneList WHERE @all = 1 OR zone_id = @zone ORDER BY zone_name;
    SELECT admin_id AS [ID], admin_name AS [Administrator], role AS [Role], zone_name AS [Zone]
    FROM dbo.h_AdminList WHERE @all = 1 ORDER BY admin_name;
    SELECT c.customer_id AS [ID], c.customer_name AS [Customer], c.account_status AS [Status],
           c.active_zone AS [Active zone], blacklist.reason AS [Blacklist reason], c.username AS [Username],
           blacklist.blacklisted_by AS [Blacklisted by],
           CAST(CASE WHEN blacklist.admin_id = @id THEN 1 ELSE 0 END AS bit) AS [Can lift blacklist]
    FROM dbo.h_CustomerList c LEFT JOIN dbo.h_BlacklistedCustomers blacklist ON blacklist.customer_id = c.customer_id
    WHERE dbo.h_AdminCanManageCustomer(@id, c.customer_id) = 1 ORDER BY c.customer_name;
    SELECT v.promo_code AS [Code], c.customer_name AS [Customer], v.amount AS [Amount], v.is_percentage AS [Percentage],
           v.expiry_date AS [Expires]
    FROM dbo.ActiveVouchers v JOIN dbo.h_CustomerList c ON c.customer_id = v.customer_id
    WHERE dbo.h_AdminCanManageCustomer(@id, c.customer_id) = 1 ORDER BY v.expiry_date;
    SELECT r.zone_name AS [Zone], r.number_of_orders AS [Orders], r.avg_order_total AS [Average order total],
           r.platform_commission AS [Commission]
    FROM dbo.h_ZoneList z CROSS APPLY dbo.ZoneOrderReport(z.zone_id, @from, @to) r
    WHERE @all = 1 OR z.zone_id = @zone ORDER BY r.zone_name;
    IF @all = 1
        SELECT rider_rank AS [Rank], rider_name AS [Rider], completed_delivery_count AS [Completed]
        FROM dbo.TopRiders(@from, @to) ORDER BY rider_rank;
    ELSE
        SELECT TOP (5) ROW_NUMBER() OVER (ORDER BY earnings.completed_deliveries DESC, rider.rider_id) AS [Rank],
               rider.rider_name AS [Rider], earnings.completed_deliveries AS [Completed]
        FROM dbo.RiderPerformanceSummary rider
        CROSS APPLY dbo.My_Earnings(rider.rider_id, @from, @to) earnings
        WHERE rider.zone_name = (SELECT zone_name FROM dbo.h_ZoneList WHERE zone_id = @zone)
          AND earnings.completed_deliveries > 0
        ORDER BY earnings.completed_deliveries DESC, rider.rider_id;
    SELECT p.product_name AS [Product], p.business_name AS [Business], p.units_sold AS [Units], p.total_revenue AS [Sales]
    FROM dbo.TopSellingProducts p
    WHERE @all = 1 OR EXISTS (
        SELECT 1 FROM dbo.allBusinessProfiles business
        CROSS APPLY dbo.h_BusinessProducts(business.business_id) item
        WHERE item.product_id = p.product_id AND dbo.h_AdminCanManageBusiness(@id, business.business_id) = 1
    ) ORDER BY p.units_sold DESC;

    SELECT work_date, SUM(suborders), SUM(gross_sales), SUM(delivery_fees), SUM(commission)
    FROM @revenue GROUP BY work_date ORDER BY work_date;

    SELECT COALESCE(SUM(earnings.completed_deliveries), 0),
           COUNT(CASE WHEN earnings.completed_deliveries > 0 THEN 1 END)
    FROM dbo.RiderPerformanceSummary rider
    CROSS APPLY dbo.My_Earnings(rider.rider_id, @from, @to) earnings
    WHERE @all = 1 OR rider.zone_name = (SELECT zone_name FROM dbo.h_ZoneList WHERE zone_id = @zone);
    """;

    private const string Partner = """
    SET NOCOUNT ON;
    DECLARE @business int = (SELECT business_id FROM dbo.h_MyBusiness(@id));
    SELECT COALESCE(
               (SELECT profile.partner_name FROM dbo.allBusinessProfiles profile WHERE profile.business_id = @business),
               'Business partner'),
           COALESCE((SELECT business_name FROM dbo.h_MyBusiness(@id)), 'Business partner'),
           CAST(NULL AS bit);

    SELECT (SELECT COUNT(*) FROM dbo.h_MyProducts(@id)),
           (SELECT COALESCE(SUM(units_sold),0) FROM dbo.BusinessSalesReport(@business,@from,@to)),
           (SELECT COALESCE(SUM(revenue_per_product),0) FROM dbo.BusinessSalesReport(@business,@from,@to)),
           (SELECT avg_rating FROM dbo.BusinessFeedbackOverview(@business)), 0;
    SELECT business_name AS [Business], business_type AS [Type], status AS [Status], zone_name AS [Zone],
           opening_hour AS [Opens], closing_hour AS [Closes], link_website AS [Website],
           suspension_reason AS [Suspension reason]
    FROM dbo.h_MyBusiness(@id);
    SELECT phone AS [Phone] FROM dbo.h_BusinessPhones(@business);
    SELECT product_id AS [ID], product_name AS [Product], category AS [Category], price AS [Price],
           discount_amount AS [Discount], is_available AS [Available], description AS [Description]
    FROM dbo.h_MyProducts(@id) ORDER BY product_name;
    SELECT product_name AS [Product], units_sold AS [Units sold], revenue_per_product AS [Sales]
    FROM dbo.BusinessSalesReport(@business,@from,@to) ORDER BY units_sold DESC;
    SELECT avg_rating AS [Average rating], number_of_feedbacks AS [Reviews], five_star AS [5 stars],
           four_star AS [4 stars], three_star AS [3 stars], two_star AS [2 stars], one_star AS [1 star]
    FROM dbo.BusinessFeedbackOverview(@business);
    """;

    private const string Rider = """
    SET NOCOUNT ON;
    SELECT rider_name, CONCAT(zone_name, ' · ', vehicle_type), is_available
    FROM dbo.h_RiderProfile(@id) WHERE account_status = 'Active';
    SELECT completed_deliveries, total_earnings,
           (SELECT COUNT(*) FROM dbo.My_Active_Deliveries(@id)),
           (SELECT avg_rating FROM dbo.My_Rating_Summary(@id)), 0
    FROM dbo.My_Earnings(@id,@from,@to);
    SELECT a.delivery_id AS [ID], a.order_id AS [Order], a.business_name AS [Pickup business],
           b.zone_name AS [Pickup zone], address_description AS [Drop-off address], a.status AS [Status],
           a.assigned_at AS [Assigned], b.expected_delivery_time AS [Expected minutes]
    FROM dbo.My_Active_Deliveries(@id) a
    CROSS APPLY dbo.h_OrderSubOrders(a.order_id) s
    CROSS APPLY dbo.h_BusinessDetails(s.business_id) b
    WHERE s.delivery_id = a.delivery_id
    ORDER BY a.assigned_at DESC, a.delivery_id DESC;
    SELECT order_id AS [Order], business_name AS [Business], status AS [Status], assigned_at AS [Assigned],
           delivered_at AS [Delivered], tracking_time AS [Minutes]
    FROM dbo.My_Delivery_History(@id,@from,@to) ORDER BY assigned_at DESC;
    SELECT avg_rating AS [Average rating], ratings_count AS [Ratings], five_star AS [5 stars], four_star AS [4 stars],
           three_star AS [3 stars], two_star AS [2 stars], one_star AS [1 star]
    FROM dbo.My_Rating_Summary(@id);
    SELECT dates.day AS [Date], earnings.completed_deliveries AS [Completed], earnings.total_earnings AS [Earnings · EGP]
    FROM (SELECT DISTINCT CAST(delivered_at AS date) AS day
          FROM dbo.My_Delivery_History(@id, CONVERT(date, '00010101'), @to)
          WHERE CAST(delivered_at AS date) BETWEEN @from AND @to) dates
    CROSS APPLY dbo.My_Earnings(@id, dates.day, dates.day) earnings ORDER BY dates.day DESC;
    """;

    public async Task<RiderAccountProfile?> LoadRiderAccountAsync(int riderId, CancellationToken token)
    {
        const string sql = """
    SELECT rider_name, zone_name, vehicle_type, account_status
    FROM dbo.h_RiderProfile(@rider_id)
    WHERE account_status = 'Active';
    """;
        await using var connection = new SqlConnection(configuration.GetConnectionString("Marketplace"));
        await connection.OpenAsync(token);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@rider_id", SqlDbType.Int).Value = riderId;
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) return null;

        return new RiderAccountProfile(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), []);
    }

    public async Task<ManagementViewModel?> LoadAsync(string role, int id, DateOnly from, DateOnly to, CancellationToken token,
        bool adminOverview = false,
        AdminRevenueFilter? revenueFilter = null)
    {
        var (sql, labels, panels) = role switch
        {
            "admin" => (Admin, new[] { "Total orders", "Commission · EGP", "Active businesses", "Available riders" },
                AdminSections.Select(section => (section.Title, section.Actions)).ToArray()),
            "partner" => (Partner, new[] { "Products", "Units sold", "Sales · EGP", "Average rating" },
                new (string, string?)[] { ("Business profile", "Business"), ("Business phone numbers", null),
                    ("Products and promotions", "Product"), ("Sales by product", null), ("Customer feedback", null) }),
            "rider" => (Rider, new[] { "Completed deliveries", "Earnings · EGP", "Active deliveries", "Average rating" },
                new (string, string?)[] { ("Active deliveries", "Delivery"), ("Delivery history", null), ("Rating breakdown", null),
                ("Daily earnings", null) }),
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = id;
        command.Parameters.Add("@from", SqlDbType.Date).Value = from.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@to", SqlDbType.Date).Value = to.ToDateTime(TimeOnly.MinValue);
        if (role == "admin")
        {
            command.Parameters.Add("@admin_overview", SqlDbType.Bit).Value = adminOverview;
            command.Parameters.Add("@revenue_zone_id", SqlDbType.Int).Value = (object?)revenueFilter?.ZoneId ?? DBNull.Value;
            command.Parameters.Add("@revenue_business_type", SqlDbType.VarChar, 20).Value = (object?)revenueFilter?.BusinessType ?? DBNull.Value;
        }
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token))
        {
            return null;
        }
        var name = reader.GetString(0);
        var subtitle = reader.GetString(1);
        var summaryOnly = role == "admin" && adminOverview;
        if (summaryOnly)
        {
            labels[0] = "Orders today";
            labels[1] = "Commission today · EGP";
        }
        bool? available = reader.IsDBNull(2) ? null : reader.GetBoolean(2);
        var metrics = new List<ManagementMetric>();
        var warnings = 0;
        await reader.NextResultAsync(token);
        if (await reader.ReadAsync(token))
        {
            for (var index = 0; index < labels.Length; index++)
            {
                metrics.Add(new(labels[index], Format(reader[index])));
            }
            warnings = reader.GetInt32(4);
            if (summaryOnly)
            {
                if (!reader.IsDBNull(5))
                    metrics.Add(new("Avg. pickup-to-delivery today", $"{reader.GetDecimal(5):0.##} min"));
                metrics.Add(new("Low ratings today", reader.GetInt32(6).ToString("N0")));
            }
        }
        var result = new List<ManagementPanel>();
        foreach (var (title, actions) in panels)
        {
            if (summaryOnly && result.Count > 0)
            {
                result.Add(new(title, [], [], actions));
                continue;
            }
            await reader.NextResultAsync(token);
            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
            var rows = new List<object?[]>();
            while (await reader.ReadAsync(token))
            {
                var row = new object[reader.FieldCount];
                reader.GetValues(row);
                rows.Add(row);
            }
            result.Add(new(title, columns, rows, actions));
        }
        ManagementPanel? lowFeedback = null;
        if (summaryOnly && await reader.NextResultAsync(token))
        {
            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
            var rows = new List<object?[]>();
            while (await reader.ReadAsync(token))
            {
                var row = new object[reader.FieldCount];
                reader.GetValues(row);
                rows.Add(row);
            }
            lowFeedback = new("Reviews rated 2 stars or less", columns, rows);
        }
        var revenueDays = new List<AdminRevenueDay>();
        var completed = 0;
        var deliveringRiders = 0;
        if (role == "admin" && !summaryOnly && await reader.NextResultAsync(token))
        {
            while (await reader.ReadAsync(token))
                revenueDays.Add(new(reader.GetDateTime(0), reader.GetInt32(1), reader.GetDecimal(2),
                    reader.GetDecimal(3), reader.GetDecimal(4)));
            if (await reader.NextResultAsync(token) && await reader.ReadAsync(token))
            {
                completed = reader.GetInt32(0);
                deliveringRiders = reader.GetInt32(1);
            }
        }
        return new ManagementViewModel(role, name, subtitle, from, to, metrics, result, warnings, available)
        {
            AdminLowFeedback = lowFeedback,
            AdminRevenueDays = revenueDays,
            RevenueFilter = revenueFilter,
            AdminCompletedDeliveries = completed,
            AdminRidersWithDeliveries = deliveringRiders
        };
    }

    public static string Format(object? value) => value switch
    {
        null or DBNull => "—",
        decimal number => number.ToString("N2", CultureInfo.InvariantCulture),
        DateTime date => date.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
        TimeSpan time => time.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
        bool state => state ? "Active" : "Inactive",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "—"
    };

    public async Task<int> UpdateAsync(int id, string role, string action, int? target, bool? available,
        string? name, string? description, string? category, decimal? price, decimal? discount,
        TimeOnly? opening, TimeOnly? closing, string? phone, string? website, ManagementOptions options, CancellationToken token)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, token);

        async Task<object?> ReadAsync(string query, bool includeTarget = false)
        {
            await using var command = new SqlCommand(query, connection, transaction);
            command.Parameters.Add("@id", SqlDbType.Int).Value = id;
            if (includeTarget) command.Parameters.Add("@target", SqlDbType.Int).Value = (object?)target ?? DBNull.Value;
            return await command.ExecuteScalarAsync(token);
        }

        if (role == "admin" && await ReadAsync("SELECT admin_id FROM dbo.h_AdminProfile(@id);") is null)
            return -3;
        if (role == "rider" &&
            await ReadAsync("SELECT rider_id FROM dbo.h_RiderProfile(@id) WHERE account_status = 'Active';") is null)
            return -3;
        if (role == "admin" && action == "voucher" &&
            await ReadAsync("SELECT 1 WHERE dbo.h_AdminCanManageCustomer(@id, @target) = 1;", includeTarget: true) is null)
            return -3;
        if (role == "rider" && action is ("pickup" or "deliver") &&
            await ReadAsync("SELECT 1 FROM dbo.My_Active_Deliveries(@id) WHERE delivery_id = @target;", includeTarget: true) is null)
            return -3;
        if (role == "partner" && action is ("promotion" or "product-availability") &&
            await ReadAsync("SELECT 1 FROM dbo.h_MyProducts(@id) WHERE product_id = @target;", includeTarget: true) is null)
            return -3;

        int? businessId = null;
        if (role == "partner" && action is ("save-product" or "edit-business" or "add-business-phone"))
        {
            businessId = await ReadAsync("SELECT business_id FROM dbo.h_MyBusiness(@id);") as int?;
            if (businessId is null && action != "save-product") return -3;
        }

        Task<int> Run(string procedure, params SqlParameter[] parameters) =>
            MarketplaceProcedure.ExecuteAsync(connection, transaction, $"dbo.{procedure}", token, parameters);

        var result = (role, action) switch
        {
            ("admin", "approve") => await Run("Approve_Business",
                Parameter("@business_id", SqlDbType.Int, target),
                Parameter("@admin_id", SqlDbType.Int, id)),
            ("admin", "reject") => await Run("Reject_Business",
                Parameter("@business_id", SqlDbType.Int, target),
                Parameter("@admin_id", SqlDbType.Int, id)),
            ("admin", "suspend") => await Run("Suspend_Business",
                Parameter("@business_id", SqlDbType.Int, target),
                Parameter("@admin_id", SqlDbType.Int, id),
                Parameter("@reason", SqlDbType.VarChar, Text(description), 255)),
            ("admin", "reinstate") => await Run("Reinstate_Business",
                Parameter("@business_id", SqlDbType.Int, target),
                Parameter("@super_admin_id", SqlDbType.Int, id)),
            ("admin", "create-zone") => await Run("Create_Zone",
                Parameter("@zone_name", SqlDbType.VarChar, Text(category), 50),
                Parameter("@delivery_fee", SqlDbType.Decimal, price),
                Parameter("@super_admin_id", SqlDbType.Int, id)),
            ("admin", "zone-fee") => await Run("Update_Zone_Fee",
                Parameter("@zone_id", SqlDbType.Int, target),
                Parameter("@new_fee", SqlDbType.Decimal, price),
                Parameter("@super_admin_id", SqlDbType.Int, id)),
            ("admin", "assign-zone") => await Run("Assign_Admin_Zone",
                Parameter("@admin_id", SqlDbType.Int, target),
                Parameter("@zone_id", SqlDbType.Int, options.ZoneId),
                Parameter("@super_admin_id", SqlDbType.Int, id)),
            ("admin", "create-admin") => await Run("Create_Admin",
                Parameter("@first_name", SqlDbType.VarChar, Text(options.FirstName), 30),
                Parameter("@middle_name", SqlDbType.VarChar, Text(options.MiddleName), 30),
                Parameter("@last_name", SqlDbType.VarChar, Text(options.LastName), 30),
                Parameter("@username", SqlDbType.VarChar, Text(options.Username), 30),
                Parameter("@password", SqlDbType.VarChar, options.Password, 30),
                Parameter("@email", SqlDbType.VarChar, Text(options.Email), 100),
                Parameter("@phone", SqlDbType.Char, null, 11),
                Parameter("@dob", SqlDbType.Date, null),
                Parameter("@role", SqlDbType.VarChar, Text(options.Type), 20),
                Parameter("@zone_id", SqlDbType.Int, options.ZoneId),
                Parameter("@super_admin_id", SqlDbType.Int, id)),
            ("admin", "voucher") => await Run("Issue_Voucher",
                Parameter("@customer_id", SqlDbType.Int, target),
                Parameter("@promo_code", SqlDbType.VarChar, Text(name), 30),
                Parameter("@is_percentage", SqlDbType.Bit, available),
                Parameter("@amount", SqlDbType.Decimal, price),
                Parameter("@expiry_date", SqlDbType.Date, options.Expiry?.ToDateTime(TimeOnly.MinValue)),
                Parameter("@admin_id", SqlDbType.Int, id)),
            ("admin", "blacklist") => await Run("Blacklist_Customer",
                Parameter("@customer_id", SqlDbType.Int, target),
                Parameter("@admin_id", SqlDbType.Int, id),
                Parameter("@reason", SqlDbType.VarChar, Text(description), 255)),
            ("admin", "lift-blacklist") => await Run("Lift_Customer_Blacklist",
                Parameter("@customer_id", SqlDbType.Int, target),
                Parameter("@admin_id", SqlDbType.Int, id)),
            ("rider", "availability") => await Run("Set_Rider_Availability",
                Parameter("@rider_id", SqlDbType.Int, id),
                Parameter("@is_available", SqlDbType.Bit, available)),
            ("rider", "pickup") => await Run("Mark_Picked_Up",
                Parameter("@delivery_id", SqlDbType.Int, target)),
            ("rider", "deliver") => await Run("Mark_Delivered",
                Parameter("@delivery_id", SqlDbType.Int, target)),
            ("partner", "save-product") => await Run("Upsert_Product",
                Parameter("@business_id", SqlDbType.Int, businessId),
                Parameter("@product_id", SqlDbType.Int, target),
                Parameter("@name", SqlDbType.VarChar, Text(name), 100),
                Parameter("@description", SqlDbType.VarChar, Text(description), 255),
                Parameter("@category", SqlDbType.VarChar, Text(category), 50),
                Parameter("@price", SqlDbType.Decimal, price),
                Parameter("@is_available", SqlDbType.Bit, available)),
            ("partner", "promotion") => await Run("Set_Product_Promotion",
                Parameter("@product_id", SqlDbType.Int, target),
                Parameter("@discount_amount", SqlDbType.Decimal, discount)),
            ("partner", "product-availability") => await Run("Toggle_Product_Status",
                Parameter("@product_id", SqlDbType.Int, target),
                Parameter("@is_available", SqlDbType.Bit, available)),
            ("partner", "edit-business") => await Run("Update_Business_Info",
                Parameter("@business_id", SqlDbType.Int, businessId),
                Parameter("@opening_hour", SqlDbType.Time, opening?.ToTimeSpan()),
                Parameter("@closing_hour", SqlDbType.Time, closing?.ToTimeSpan()),
                Parameter("@phone", SqlDbType.Char, null, 11),
                Parameter("@link_website", SqlDbType.VarChar, Text(website), 255)),
            ("partner", "add-business-phone") => await Run("Update_Business_Info",
                Parameter("@business_id", SqlDbType.Int, businessId),
                Parameter("@opening_hour", SqlDbType.Time, null),
                Parameter("@closing_hour", SqlDbType.Time, null),
                Parameter("@phone", SqlDbType.Char, Text(phone), 11),
                Parameter("@link_website", SqlDbType.VarChar, null, 255)),
            ("partner", "register-business") => await Run("Register_Business",
                Parameter("@partner_id", SqlDbType.Int, id),
                Parameter("@name", SqlDbType.VarChar, Text(name), 100),
                Parameter("@description", SqlDbType.VarChar, Text(description), 255),
                Parameter("@link_website", SqlDbType.VarChar, Text(website), 255),
                Parameter("@zone_id", SqlDbType.Int, options.ZoneId),
                Parameter("@opening_hour", SqlDbType.Time, opening?.ToTimeSpan()),
                Parameter("@closing_hour", SqlDbType.Time, closing?.ToTimeSpan()),
                Parameter("@expected_delivery_time", SqlDbType.Int, options.DeliveryMinutes),
                Parameter("@phone", SqlDbType.Char, Text(phone), 11),
                Parameter("@business_type", SqlDbType.VarChar, Text(options.Type), 20),
                Parameter("@cuisine_type", SqlDbType.VarChar, Text(category), 50),
                Parameter("@food_category", SqlDbType.VarChar, Text(options.FoodCategory), 50),
                Parameter("@pharmacy_type", SqlDbType.VarChar, Text(category), 50)),
            _ => -3
        };

        if (result == 0) await transaction.CommitAsync(token);
        return result;
    }

    private static object Text(string? value) => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();
}
