-- Team 136 supplemental read helpers.
-- Run after the original MS3_Database_Solution.sql with that database selected.
CREATE OR ALTER FUNCTION dbo.Team136_MyFavoriteBusinesses (@customer_id int)
RETURNS TABLE
AS
RETURN
(
    SELECT business_id FROM dbo.Favorite_Business WHERE customer_id = @customer_id
);
GO

CREATE OR ALTER FUNCTION dbo.Team136_ReconciliationByZone ()
RETURNS TABLE
AS
RETURN
(
    SELECT report.order_id, orders.zone_id, report.expected_total, report.order_total, report.payment_amount
    FROM dbo.Reconcile_Order_Totals() report
    JOIN dbo.Orders orders ON orders.order_id = report.order_id
);
GO

CREATE OR ALTER FUNCTION dbo.Team136_ZoneDeliveryPeriod (@zone_id int, @from date, @to date)
RETURNS TABLE
AS
RETURN
(
    SELECT COUNT(*) AS delivery_count,
           CAST(AVG(delivery.tracking_time * 1.0) AS decimal(10,2)) AS avg_tracking_time
    FROM dbo.Delivery delivery
    JOIN dbo.SubOrder suborder ON suborder.suborder_id = delivery.suborder_id
    JOIN dbo.Orders orders ON orders.order_id = suborder.order_id
    WHERE orders.zone_id = @zone_id AND suborder.status = 'Delivered'
      AND CAST(delivery.delivered_at AS date) BETWEEN @from AND @to
);
GO

CREATE OR ALTER FUNCTION dbo.Team136_ZoneLowRatings (@zone_id int, @day date)
RETURNS TABLE
AS
RETURN
(
    SELECT COUNT(*) AS low_ratings
    FROM dbo.Feedback feedback
    JOIN dbo.SubOrder suborder ON suborder.suborder_id = feedback.suborder_id
    JOIN dbo.Orders orders ON orders.order_id = suborder.order_id
    WHERE orders.zone_id = @zone_id AND feedback.rating <= 2
      AND CAST(feedback.feedback_date AS date) = @day
);
GO
