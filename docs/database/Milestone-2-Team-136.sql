-- Nour Waleed Shehabeldin
CREATE DATABASE LocalDeliveryMarketplace_Team_136;
GO

USE LocalDeliveryMarketplace_Team_136;
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE createAllTables
AS
BEGIN
    CREATE TABLE Zone (
        zone_id INT IDENTITY (1, 1) PRIMARY KEY,
        zone_name VARCHAR (50) NOT NULL UNIQUE,
        delivery_fee DECIMAL (10, 2) NOT NULL CHECK (delivery_fee >= 0)
    );
    CREATE TABLE Users (
        user_id INT IDENTITY (1, 1) PRIMARY KEY,
        first_name VARCHAR (30) NOT NULL,
        middle_name VARCHAR (30),
        last_name VARCHAR (30) NOT NULL,
        username VARCHAR (30) NOT NULL UNIQUE,
        password VARCHAR (30) NOT NULL,
        email VARCHAR (100) NOT NULL UNIQUE,
        dob DATE,
        account_status VARCHAR (20) DEFAULT 'Active' NOT NULL
    );
    CREATE TABLE User_Phone (
        user_id INT FOREIGN KEY REFERENCES Users (user_id),
        phone CHAR (11),
        PRIMARY KEY (user_id, phone)
    );
    CREATE TABLE Admin (
        admin_id INT PRIMARY KEY FOREIGN KEY REFERENCES Users (user_id),
        ROLE VARCHAR (20) DEFAULT 'Super Admin' NOT NULL,
        zone_id INT FOREIGN KEY REFERENCES Zone (zone_id) NULL
    );
    CREATE TABLE Partner (
        partner_id INT PRIMARY KEY FOREIGN KEY REFERENCES Users (user_id)
    );
    CREATE TABLE Rider (
        rider_id INT PRIMARY KEY FOREIGN KEY REFERENCES Users (user_id),
        vehicle_type VARCHAR (30) NOT NULL,
        plate_no VARCHAR (15) NOT NULL UNIQUE,
        license_no VARCHAR (20) NOT NULL UNIQUE,
        is_available BIT DEFAULT 1 NOT NULL,
        zone_id INT NOT NULL FOREIGN KEY REFERENCES Zone (zone_id)
    );
    CREATE TABLE Customer (
        customer_id INT PRIMARY KEY FOREIGN KEY REFERENCES Users (user_id),
        wallet_balance DECIMAL (10, 2) DEFAULT 0 NOT NULL CHECK (wallet_balance >= 0)
    );
    CREATE TABLE Address (
        address_id INT IDENTITY (1, 1) PRIMARY KEY,
        description VARCHAR (150) NOT NULL,
        is_active BIT DEFAULT 1 NOT NULL,
        customer_id INT NOT NULL FOREIGN KEY REFERENCES Customer (customer_id),
        zone_id INT NOT NULL FOREIGN KEY REFERENCES Zone (zone_id)
    );
    CREATE TABLE Card (
        card_id INT IDENTITY (1, 1) PRIMARY KEY,
        card_no CHAR (16) NOT NULL,
        card_holder_name VARCHAR (100) NOT NULL,
        expiration_date DATE NOT NULL,
        customer_id INT NOT NULL FOREIGN KEY REFERENCES Customer (customer_id),
        UNIQUE (customer_id, card_no)
    );
    CREATE TABLE Business (
        business_id INT IDENTITY (1, 1) PRIMARY KEY,
        name VARCHAR (100) NOT NULL,
        description VARCHAR (255),
        link_website VARCHAR (255),
        opening_hour TIME NOT NULL,
        closing_hour TIME NOT NULL,
        expected_delivery_time INT NOT NULL CHECK (expected_delivery_time > 0),
        status VARCHAR (20) DEFAULT 'Pending' NOT NULL,
        suspension_reason VARCHAR (255),
        partner_id INT NOT NULL UNIQUE FOREIGN KEY REFERENCES Partner (partner_id),
        zone_id INT NOT NULL FOREIGN KEY REFERENCES Zone (zone_id)
    );
    CREATE TABLE Business_Phone (
        business_id INT FOREIGN KEY REFERENCES Business (business_id),
        phone CHAR (11),
        PRIMARY KEY (business_id, phone)
    );
    CREATE TABLE Restaurant (
        business_id INT PRIMARY KEY FOREIGN KEY REFERENCES Business (business_id),
        cuisine_type VARCHAR (50) NOT NULL,
        food_category VARCHAR (50) NOT NULL
    );
    CREATE TABLE Pharmacy (
        business_id INT PRIMARY KEY FOREIGN KEY REFERENCES Business (business_id),
        pharmacy_type VARCHAR (50) NOT NULL
    );
    CREATE TABLE Blacklist (
        customer_id INT PRIMARY KEY FOREIGN KEY REFERENCES Customer (customer_id),
        admin_id INT NOT NULL FOREIGN KEY REFERENCES Admin (admin_id),
        reason VARCHAR (255) NOT NULL
    );
    CREATE TABLE Product (
        product_id INT IDENTITY (1, 1) PRIMARY KEY,
        name VARCHAR (100) NOT NULL,
        description VARCHAR (255),
        category VARCHAR (50) NOT NULL,
        price DECIMAL (10, 2) NOT NULL CHECK (price > 0),
        discount_amount DECIMAL (10, 2) DEFAULT 0 NOT NULL,
        is_available BIT DEFAULT 1 NOT NULL,
        business_id INT NOT NULL FOREIGN KEY REFERENCES Business (business_id),
        CHECK (discount_amount <= 0.5 * price
               AND discount_amount >= 0)
    );
    CREATE TABLE Favorite_Business (
        customer_id INT FOREIGN KEY REFERENCES Customer (customer_id),
        business_id INT FOREIGN KEY REFERENCES Business (business_id),
        PRIMARY KEY (customer_id, business_id)
    );
    CREATE TABLE Favorite_Product (
        customer_id INT FOREIGN KEY REFERENCES Customer (customer_id),
        product_id INT FOREIGN KEY REFERENCES Product (product_id),
        PRIMARY KEY (customer_id, product_id)
    );
    CREATE TABLE Voucher (
        voucher_id INT IDENTITY (1, 1) PRIMARY KEY,
        promo_code VARCHAR (30) NOT NULL UNIQUE,
        is_percentage BIT NOT NULL,
        amount DECIMAL (10, 2) NOT NULL CHECK (amount > 0),
        expiry_date DATE NOT NULL,
        status VARCHAR (20) DEFAULT 'Unused' NOT NULL,
        customer_id INT NOT NULL FOREIGN KEY REFERENCES Customer (customer_id)
    );
    CREATE TABLE Cart (
        cart_id INT IDENTITY (1, 1) PRIMARY KEY,
        status VARCHAR (20) DEFAULT 'Active' NOT NULL,
        created_at DATETIME DEFAULT GETDATE() NOT NULL,
        customer_id INT NOT NULL FOREIGN KEY REFERENCES Customer (customer_id),
        address_id INT NOT NULL FOREIGN KEY REFERENCES Address (address_id)
    );
    CREATE TABLE CartItem (
        cart_id INT FOREIGN KEY REFERENCES Cart (cart_id),
        product_id INT FOREIGN KEY REFERENCES Product (product_id),
        quantity INT NOT NULL CHECK (quantity BETWEEN 1 AND 10),
        notes VARCHAR (255),
        unit_price DECIMAL (10, 2),
        PRIMARY KEY (cart_id, product_id)
    );
    CREATE TABLE Orders (
        order_id INT IDENTITY (1, 1) PRIMARY KEY,
        order_date DATETIME NOT NULL,
        status VARCHAR (20) DEFAULT 'Placed' NOT NULL,
        discount_amount DECIMAL (10, 2) DEFAULT 0 NOT NULL,
        total_amount DECIMAL (10, 2) NOT NULL,
        cart_id INT NOT NULL UNIQUE FOREIGN KEY REFERENCES Cart (cart_id),
        zone_id INT NOT NULL FOREIGN KEY REFERENCES Zone (zone_id),
        voucher_id INT FOREIGN KEY REFERENCES Voucher (voucher_id)
    );
    CREATE TABLE SubOrder (
        suborder_id INT IDENTITY (1, 1) PRIMARY KEY,
        status VARCHAR (20) DEFAULT 'Placed' NOT NULL,
        total_price DECIMAL (10, 2) NOT NULL,
        delivery_fee DECIMAL (10, 2) NOT NULL,
        order_id INT NOT NULL FOREIGN KEY REFERENCES Orders (order_id),
        business_id INT NOT NULL FOREIGN KEY REFERENCES Business (business_id),
        UNIQUE (order_id, business_id)
    );
    CREATE TABLE Delivery (
        delivery_id INT IDENTITY (1, 1) PRIMARY KEY,
        assigned_at DATETIME NOT NULL,
        picked_up_at DATETIME,
        delivered_at DATETIME,
        tracking_time INT,
        rider_rating INT CHECK (rider_rating BETWEEN 1 AND 5),
        suborder_id INT NOT NULL UNIQUE FOREIGN KEY REFERENCES SubOrder (suborder_id),
        rider_id INT NOT NULL FOREIGN KEY REFERENCES Rider (rider_id)
    );
    CREATE TABLE Payment (
        payment_id INT IDENTITY (1, 1) PRIMARY KEY,
        amount DECIMAL (10, 2) NOT NULL,
        currency VARCHAR (3) DEFAULT 'EGP' NOT NULL,
        METHOD VARCHAR (20) NOT NULL,
        transaction_date DATETIME NOT NULL,
        refunded_amount DECIMAL (10, 2) DEFAULT 0 NOT NULL,
        order_id INT NOT NULL UNIQUE FOREIGN KEY REFERENCES Orders (order_id),
        card_id INT FOREIGN KEY REFERENCES Card (card_id),
        CHECK (refunded_amount <= amount)
    );
    CREATE TABLE Feedback (
        feedback_id INT IDENTITY (1, 1) PRIMARY KEY,
        headline VARCHAR (100) NOT NULL,
        description VARCHAR (500),
        rating INT NOT NULL CHECK (rating BETWEEN 1 AND 5),
        feedback_date DATETIME DEFAULT GETDATE() NOT NULL,
        suborder_id INT NOT NULL UNIQUE FOREIGN KEY REFERENCES SubOrder (suborder_id)
    );
END
GO

EXECUTE createAllTables ;
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE dropAllTables
AS
BEGIN
    DROP TABLE IF EXISTS Feedback;
    DROP TABLE IF EXISTS Payment;
    DROP TABLE IF EXISTS Delivery;
    DROP TABLE IF EXISTS CartItem;
    DROP TABLE IF EXISTS Favorite_Product;
    DROP TABLE IF EXISTS Favorite_Business;
    DROP TABLE IF EXISTS Blacklist;
    DROP TABLE IF EXISTS Restaurant;
    DROP TABLE IF EXISTS Pharmacy;
    DROP TABLE IF EXISTS Business_Phone;
    DROP TABLE IF EXISTS User_Phone;
    DROP TABLE IF EXISTS SubOrder;
    DROP TABLE IF EXISTS Orders;
    DROP TABLE IF EXISTS Cart;
    DROP TABLE IF EXISTS Card;
    DROP TABLE IF EXISTS Voucher;
    DROP TABLE IF EXISTS Address;
    DROP TABLE IF EXISTS Product;
    DROP TABLE IF EXISTS ADMIN;
    DROP TABLE IF EXISTS Rider;
    DROP TABLE IF EXISTS Customer;
    DROP TABLE IF EXISTS Business;
    DROP TABLE IF EXISTS Partner;
    DROP TABLE IF EXISTS ZONE;
    DROP TABLE IF EXISTS Users;
END
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE dropAllProceduresFunctionsViews
AS
BEGIN
    DROP PROCEDURE IF EXISTS createAllTables;
    DROP PROCEDURE IF EXISTS dropAllTables;
    DROP PROCEDURE IF EXISTS clearAllTables;
    DROP PROCEDURE IF EXISTS RegisterUser;
    DROP PROCEDURE IF EXISTS Cancel_Customer_Orders;
    DROP PROCEDURE IF EXISTS Customer_Register;
    DROP PROCEDURE IF EXISTS Partner_Register;
    DROP PROCEDURE IF EXISTS Rider_Register;
    DROP PROCEDURE IF EXISTS Change_Password;
    DROP PROCEDURE IF EXISTS Create_Admin;
    DROP PROCEDURE IF EXISTS Approve_Business;
    DROP PROCEDURE IF EXISTS Reject_Business;
    DROP PROCEDURE IF EXISTS Suspend_Business;
    DROP PROCEDURE IF EXISTS Reinstate_Business;
    DROP PROCEDURE IF EXISTS Create_Zone;
    DROP PROCEDURE IF EXISTS Update_Zone_Fee;
    DROP PROCEDURE IF EXISTS Assign_Admin_Zone;
    DROP PROCEDURE IF EXISTS Issue_Voucher;
    DROP PROCEDURE IF EXISTS Blacklist_Customer;
    DROP PROCEDURE IF EXISTS Lift_Customer_Blacklist;
    DROP PROCEDURE IF EXISTS Register_Business;
    DROP PROCEDURE IF EXISTS Update_Business_Info;
    DROP PROCEDURE IF EXISTS Upsert_Product;
    DROP PROCEDURE IF EXISTS Toggle_Product_Status;
    DROP PROCEDURE IF EXISTS Set_Product_Promotion;
    DROP PROCEDURE IF EXISTS Add_Customer_Address;
    DROP PROCEDURE IF EXISTS Update_Delete_Customer_Address;
    DROP PROCEDURE IF EXISTS Change_Active_Address;
    DROP PROCEDURE IF EXISTS Add_Card;
    DROP PROCEDURE IF EXISTS Create_Cart;
    DROP PROCEDURE IF EXISTS Add_To_Cart;
    DROP PROCEDURE IF EXISTS Remove_From_Cart;
    DROP PROCEDURE IF EXISTS Checkout_Cart;
    DROP PROCEDURE IF EXISTS Cancel_Order;
    DROP PROCEDURE IF EXISTS Reorder;
    DROP PROCEDURE IF EXISTS Submit_Feedback;
    DROP PROCEDURE IF EXISTS Rate_Rider;
    DROP PROCEDURE IF EXISTS Toggle_Favorite;
    DROP PROCEDURE IF EXISTS Set_Rider_Availability;
    DROP PROCEDURE IF EXISTS Mark_Picked_Up;
    DROP PROCEDURE IF EXISTS Mark_Delivered;
    DROP FUNCTION IF EXISTS CustomerLoginValidation;
    DROP FUNCTION IF EXISTS PartnerLoginValidation;
    DROP FUNCTION IF EXISTS RiderLoginValidation;
    DROP FUNCTION IF EXISTS AdminLoginValidation;
    DROP FUNCTION IF EXISTS ZoneOrderReport;
    DROP FUNCTION IF EXISTS TopRiders;
    DROP FUNCTION IF EXISTS Daily_Revenue_Report;
    DROP FUNCTION IF EXISTS BusinessSalesReport;
    DROP FUNCTION IF EXISTS BusinessFeedbackOverview;
    DROP FUNCTION IF EXISTS Calculate_Voucher_Discount;
    DROP FUNCTION IF EXISTS My_Order_History;
    DROP FUNCTION IF EXISTS My_Favorites;
    DROP FUNCTION IF EXISTS Recommended_Products;
    DROP FUNCTION IF EXISTS My_Active_Deliveries;
    DROP FUNCTION IF EXISTS My_Earnings;
    DROP FUNCTION IF EXISTS My_Rating_Summary;
    DROP FUNCTION IF EXISTS My_Delivery_History;
    DROP FUNCTION IF EXISTS Search_Platform;
    DROP FUNCTION IF EXISTS Reconcile_Order_Totals;
    DROP FUNCTION IF EXISTS Nearby_Businesses_By_Category;
    DROP FUNCTION IF EXISTS Platform_Health_Snapshot;
    DROP VIEW IF EXISTS allBusinessProfiles;
    DROP VIEW IF EXISTS BusinessesPerZone;
    DROP VIEW IF EXISTS BusinessRatingsSummary;
    DROP VIEW IF EXISTS ActiveVouchers;
    DROP VIEW IF EXISTS PendingBusinessApprovals;
    DROP VIEW IF EXISTS RiderPerformanceSummary;
    DROP VIEW IF EXISTS TopSellingProducts;
    DROP VIEW IF EXISTS ZoneDeliveryPerformance;
END
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE clearAllTables
AS
BEGIN
    EXECUTE dropAllTables ;
    EXECUTE createAllTables ;
END
GO

-- Abdelmonem Walid Mohamed
CREATE VIEW dbo.allBusinessProfiles
AS
    SELECT b.business_id,
           b.name AS business_name,
           CAST (CASE WHEN r.business_id IS NOT NULL THEN 'Restaurant' WHEN ph.business_id IS NOT NULL THEN 'Pharmacy' END AS VARCHAR (20)) AS business_type,
           z.zone_name,
           u.first_name + ' ' + u.last_name AS partner_name,
           b.status,
           b.opening_hour,
           b.closing_hour
    FROM dbo.Business AS b
         INNER JOIN
         dbo.Partner AS pa
         ON pa.partner_id = b.partner_id
         INNER JOIN
         dbo.Users AS u
         ON u.user_id = pa.partner_id
         INNER JOIN
         dbo.Zone AS z
         ON z.zone_id = b.zone_id
         LEFT OUTER JOIN
         dbo.Restaurant AS r
         ON r.business_id = b.business_id
         LEFT OUTER JOIN
         dbo.Pharmacy AS ph
         ON ph.business_id = b.business_id;
GO

-- Nour Waleed Shehabeldin
CREATE VIEW BusinessesPerZone
AS
    SELECT Z.zone_id,
           Z.zone_name,
           COUNT(B.business_id) AS business_count
    FROM Business AS B
         RIGHT OUTER JOIN
         ZONE AS Z
         ON B.zone_id = Z.zone_id
            AND B.status = 'Active'
    GROUP BY Z.zone_id, Z.zone_name;
GO

-- Gamila
CREATE VIEW BusinessRatingsSummary
AS
    SELECT b.business_id,
           b.name AS business_name,
           avg(CAST (f.rating AS DECIMAL (10, 2))) AS avg_rating,
           count(f.feedback_id) AS ratings_count
    FROM business AS b
         LEFT OUTER JOIN
         suborder AS s
         ON b.business_id = s.business_id
         LEFT OUTER JOIN
         feedback AS f
         ON s.suborder_id = f.suborder_id
    GROUP BY b.business_id, b.name;
GO

-- Lama Tamer
CREATE VIEW ActiveVouchers
AS
    SELECT voucher_id,
           promo_code,
           customer_id,
           is_percentage,
           amount,
           expiry_date
    FROM Voucher
    WHERE status = 'Unused'
          AND expiry_date >= CAST (GETDATE() AS DATE);
GO

-- Abdelmonem Walid Mohamed
CREATE VIEW dbo.PendingBusinessApprovals
AS
    SELECT business_id,
           business_name,
           business_type,
           zone_name,
           partner_name
    FROM dbo.allBusinessProfiles
    WHERE status = 'Pending';
GO

-- Gamila
CREATE VIEW RiderPerformanceSummary
AS
    SELECT r.rider_id,
           u.first_name + ' ' + u.last_name AS rider_name,
           z.zone_name,
           (SELECT count(*)
            FROM delivery AS d
                 INNER JOIN
                 suborder AS s
                 ON d.suborder_id = s.suborder_id
            WHERE d.rider_id = r.rider_id
                  AND s.status = 'delivered') AS completed_deliveries,
           avg(CAST (d.rider_rating AS DECIMAL (10, 2))) AS avg_rating
    FROM rider AS r
         INNER JOIN
         users AS u
         ON r.rider_id = u.user_id
         INNER JOIN
         ZONE AS z
         ON r.zone_id = z.zone_id
         LEFT OUTER JOIN
         delivery AS d
         ON r.rider_id = d.rider_id
    GROUP BY r.rider_id, u.first_name, u.last_name, z.zone_name;
GO

-- Abdelmonem Walid Mohamed
CREATE VIEW dbo.TopSellingProducts
AS
    SELECT TOP (10) p.product_id,
                    p.name AS product_name,
                    b.name AS business_name,
                    CAST (CASE WHEN r.business_id IS NOT NULL THEN 'Restaurant' WHEN ph.business_id IS NOT NULL THEN 'Pharmacy' END AS VARCHAR (20)) AS business_type,
                    SUM(ci.quantity) AS units_sold,
                    CAST (SUM(ci.quantity * ci.unit_price) AS DECIMAL (10, 2)) AS total_revenue
    FROM dbo.Orders AS o
         INNER JOIN
         dbo.CartItem AS ci
         ON ci.cart_id = o.cart_id
         INNER JOIN
         dbo.Product AS p
         ON p.product_id = ci.product_id
         INNER JOIN
         dbo.SubOrder AS so
         ON so.order_id = o.order_id
            AND so.business_id = p.business_id
         INNER JOIN
         dbo.Business AS b
         ON b.business_id = p.business_id
         LEFT OUTER JOIN
         dbo.Restaurant AS r
         ON r.business_id = b.business_id
         LEFT OUTER JOIN
         dbo.Pharmacy AS ph
         ON ph.business_id = b.business_id
    WHERE so.status <> 'Cancelled'
    GROUP BY p.product_id, p.name, b.name, r.business_id, ph.business_id
    ORDER BY units_sold DESC, p.product_id ASC;
GO

-- Gamila
CREATE VIEW ZoneDeliveryPerformance
AS
    SELECT z.zone_id,
           z.zone_name,
           count(d.delivery_id) AS delivery_count,
           avg(CAST (d.tracking_time AS DECIMAL (10, 2))) AS avg_tracking_time
    FROM ZONE AS z
         LEFT OUTER JOIN
         orders AS o
         ON z.zone_id = o.zone_id
         LEFT OUTER JOIN
         suborder AS s
         ON o.order_id = s.order_id
            AND s.status = 'delivered'
         LEFT OUTER JOIN
         delivery AS d
         ON s.suborder_id = d.suborder_id
    GROUP BY z.zone_id, z.zone_name;
GO

-- Lama Tamer
CREATE PROCEDURE RegisterUser
@first_name VARCHAR (30), @middle_name VARCHAR (30), @last_name VARCHAR (30), @username VARCHAR (30), @password VARCHAR (30), @email VARCHAR (100), @phone CHAR (11), @dob DATE, @user_id INT OUTPUT
AS
BEGIN
    IF @first_name IS NULL
       OR @first_name = ''
       OR @last_name IS NULL
       OR @last_name = ''
       OR @username IS NULL
       OR @username = ''
       OR @password IS NULL
       OR @password = ''
       OR @email IS NULL
       OR @email = ''
       OR @phone IS NULL
       OR LEN(RTRIM(@phone)) <> 11
        RETURN -1;
    IF @dob IS NOT NULL
       AND @dob > CAST (GETDATE() AS DATE)
        RETURN -1;
    IF EXISTS (SELECT 1
               FROM Users
               WHERE username = @username)
        RETURN -2;
    IF EXISTS (SELECT 1
               FROM Users
               WHERE email = @email)
        RETURN -2;
    INSERT INTO Users (first_name, middle_name, last_name, username, password, email, dob)
    VALUES           (@first_name, @middle_name, @last_name, @username, @password, @email, @dob);
    SELECT @user_id = user_id
    FROM Users
    WHERE username = @username;
    INSERT INTO User_Phone (user_id, phone)
    VALUES                (@user_id, @phone);
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Customer_Register
@first_name VARCHAR (30), @middle_name VARCHAR (30), @last_name VARCHAR (30), @username VARCHAR (30), @password VARCHAR (30), @email VARCHAR (100), @phone CHAR (11), @dob DATE
AS
BEGIN
    DECLARE @uid AS INT, @rc AS INT;
    EXECUTE @rc = RegisterUser @first_name, @middle_name, @last_name, @username, @password, @email, @phone, @dob, @uid OUTPUT;
    IF @rc <> 0
        BEGIN
            RETURN @rc;
        END
    INSERT INTO Customer (customer_id, wallet_balance)
    VALUES              (@uid, 0);
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Partner_Register
@first_name VARCHAR (30), @middle_name VARCHAR (30), @last_name VARCHAR (30), @username VARCHAR (30), @password VARCHAR (30), @email VARCHAR (100), @phone CHAR (11), @dob DATE
AS
BEGIN
    DECLARE @uid AS INT, @rc AS INT;
    EXECUTE @rc = RegisterUser @first_name, @middle_name, @last_name, @username, @password, @email, @phone, @dob, @uid OUTPUT;
    IF @rc <> 0
        BEGIN
            RETURN @rc;
        END
    INSERT INTO Partner (partner_id)
    VALUES             (@uid);
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Rider_Register
@first_name VARCHAR (30), @middle_name VARCHAR (30), @last_name VARCHAR (30), @username VARCHAR (30), @password VARCHAR (30), @email VARCHAR (100), @phone CHAR (11), @dob DATE, @vehicle_type VARCHAR (30), @plate_no VARCHAR (15), @license_no VARCHAR (20), @zone_id INT
AS
BEGIN
    DECLARE @uid AS INT, @rc AS INT;
    IF @vehicle_type IS NULL
       OR @vehicle_type = ''
       OR @plate_no IS NULL
       OR @plate_no = ''
       OR @license_no IS NULL
       OR @license_no = ''
       OR @zone_id IS NULL
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM ZONE
                   WHERE zone_id = @zone_id)
        RETURN -1;
    IF EXISTS (SELECT 1
               FROM Rider
               WHERE plate_no = @plate_no)
        RETURN -2;
    IF EXISTS (SELECT 1
               FROM Rider
               WHERE license_no = @license_no)
        RETURN -2;
    EXECUTE @rc = RegisterUser @first_name, @middle_name, @last_name, @username, @password, @email, @phone, @dob, @uid OUTPUT;
    IF @rc <> 0
        BEGIN
            RETURN @rc;
        END
    INSERT INTO Rider (rider_id, vehicle_type, plate_no, license_no, is_available, zone_id)
    VALUES           (@uid, @vehicle_type, @plate_no, @license_no, 1, @zone_id);
    RETURN 0;
END
GO

-- Lama Tamer
CREATE FUNCTION dbo.CustomerLoginValidation
(@username VARCHAR (30), @password VARCHAR (30))
RETURNS BIT
AS
BEGIN
    IF EXISTS (SELECT 1
               FROM Users AS U
                    INNER JOIN
                    Customer AS C
                    ON C.customer_id = U.user_id
               WHERE U.username = @username
                     AND U.password = @password
                     AND U.account_status = 'Active')
        RETURN 1;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE FUNCTION dbo.PartnerLoginValidation
(@username VARCHAR (30), @password VARCHAR (30))
RETURNS BIT
AS
BEGIN
    IF EXISTS (SELECT 1
               FROM Users AS U
                    INNER JOIN
                    Partner AS P
                    ON P.partner_id = U.user_id
               WHERE U.username = @username
                     AND U.password = @password
                     AND U.account_status = 'Active')
        RETURN 1;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE FUNCTION dbo.RiderLoginValidation
(@username VARCHAR (30), @password VARCHAR (30))
RETURNS BIT
AS
BEGIN
    IF EXISTS (SELECT 1
               FROM Users AS U
                    INNER JOIN
                    Rider AS R
                    ON R.rider_id = U.user_id
               WHERE U.username = @username
                     AND U.password = @password
                     AND U.account_status = 'Active')
        RETURN 1;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE FUNCTION dbo.AdminLoginValidation
(@username VARCHAR (30), @password VARCHAR (30))
RETURNS BIT
AS
BEGIN
    IF EXISTS (SELECT 1
               FROM Users AS U
                    INNER JOIN
                    ADMIN AS A
                    ON A.admin_id = U.user_id
               WHERE U.username = @username
                     AND U.password = @password
                     AND U.account_status = 'Active')
        RETURN 1;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Change_Password
@user_id INT, @old_password VARCHAR (30), @new_password VARCHAR (30), @new_password_repeat VARCHAR (30), @success BIT OUTPUT
AS
BEGIN
    SET @success = 0;
    IF @old_password IS NULL
       OR @new_password IS NULL
       OR @new_password_repeat IS NULL
       OR @new_password = ''
        RETURN -1;
    IF @new_password <> @new_password_repeat
        RETURN -1;
    IF @new_password = @old_password
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM Users
                   WHERE user_id = @user_id
                         AND password = @old_password)
        RETURN -1;
    UPDATE Users
    SET password = @new_password
    WHERE user_id = @user_id;
    SET @success = 1;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Create_Admin
@first_name VARCHAR (30), @middle_name VARCHAR (30), @last_name VARCHAR (30), @username VARCHAR (30), @password VARCHAR (30), @email VARCHAR (100), @phone CHAR (11), @dob DATE, @role VARCHAR (20), @zone_id INT, @super_admin_id INT
AS
BEGIN
    DECLARE @uid AS INT, @rc AS INT;
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN
                   WHERE admin_id = @super_admin_id
                         AND ROLE = 'Super Admin')
        RETURN -3;
    IF @role IS NULL
        SET @role = 'Super Admin';
    IF @role <> 'Super Admin'
       AND @role <> 'Zone Admin'
        RETURN -1;
    IF @role = 'Zone Admin'
       AND @zone_id IS NULL
        RETURN -1;
    IF @role = 'Zone Admin'
       AND NOT EXISTS (SELECT 1
                       FROM ZONE
                       WHERE zone_id = @zone_id)
        RETURN -1;
    IF @role = 'Super Admin'
       AND @zone_id IS NOT NULL
        RETURN -1;
    EXECUTE @rc = RegisterUser @first_name, @middle_name, @last_name, @username, @password, @email, @phone, @dob, @uid OUTPUT;
    IF @rc <> 0
        BEGIN
            RETURN @rc;
        END
    INSERT INTO ADMIN (admin_id, ROLE, zone_id)
    VALUES           (@uid, @role, @zone_id);
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Approve_Business
@business_id INT, @admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT 1
                   FROM Business
                   WHERE business_id = @business_id)
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN
                   WHERE admin_id = @admin_id)
        RETURN -3;
    IF EXISTS (SELECT 1
               FROM ADMIN
               WHERE admin_id = @admin_id
                     AND ROLE = 'Zone Admin')
        BEGIN
            IF NOT EXISTS (SELECT 1
                           FROM ADMIN AS A, Business AS B
                           WHERE A.admin_id = @admin_id
                                 AND B.business_id = @business_id
                                 AND A.zone_id = B.zone_id)
                RETURN -3;
        END
    IF NOT EXISTS (SELECT 1
                   FROM Business
                   WHERE business_id = @business_id
                         AND status = 'Pending')
        RETURN -4;
    UPDATE Business
    SET status = 'Active'
    WHERE business_id = @business_id;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Reject_Business
@business_id INT, @admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT 1
                   FROM Business
                   WHERE business_id = @business_id)
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN
                   WHERE admin_id = @admin_id)
        RETURN -3;
    IF EXISTS (SELECT 1
               FROM ADMIN
               WHERE admin_id = @admin_id
                     AND ROLE = 'Zone Admin')
        BEGIN
            IF NOT EXISTS (SELECT 1
                           FROM ADMIN AS A, Business AS B
                           WHERE A.admin_id = @admin_id
                                 AND B.business_id = @business_id
                                 AND A.zone_id = B.zone_id)
                RETURN -3;
        END
    IF NOT EXISTS (SELECT 1
                   FROM Business
                   WHERE business_id = @business_id
                         AND status = 'Pending')
        RETURN -4;
    UPDATE Business
    SET status = 'Rejected'
    WHERE business_id = @business_id;
    RETURN 0;
END
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE Suspend_Business
@business_id INT, @admin_id INT, @reason VARCHAR (255)
AS
BEGIN
    IF NOT EXISTS (SELECT A.admin_id
                   FROM ADMIN AS A
                   WHERE A.admin_id = @admin_id)
        BEGIN
            RETURN -3;
        END
    IF NOT EXISTS (SELECT B.business_id
                   FROM Business AS B
                   WHERE B.business_id = @business_id)
        BEGIN
            RETURN -1;
        END
    IF @reason IS NULL
       OR @business_id IS NULL
       OR @admin_id IS NULL
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM ADMIN AS A
                        INNER JOIN
                        Business AS B
                        ON B.business_id = @business_id
                   WHERE A.admin_id = @admin_id
                         AND (A.role = 'Super Admin'
                              OR (A.role = 'Zone Admin'
                                  AND A.zone_id = B.zone_id)))
        BEGIN
            RETURN -3;
        END
    IF NOT EXISTS (SELECT *
                   FROM Business AS B
                   WHERE B.status = 'Active'
                         AND B.business_id = @business_id)
        BEGIN
            RETURN -4;
        END
    UPDATE Business
    SET status = 'Suspended',
        suspension_reason = @reason
    WHERE business_id = @business_id;
    UPDATE Product
    SET is_available = 0
    WHERE business_id = @business_id;
    DECLARE @CancelOrders TABLE (
        suborder_id INT,
        order_id INT,
        amount DECIMAL (10, 2));
    INSERT INTO @CancelOrders (suborder_id, order_id, amount)
    SELECT S.suborder_id AS suborder_id,
           S.order_id,
           (S.total_price + S.delivery_fee)
    FROM Suborder AS S
    WHERE business_id = @business_id
          AND (S.status = 'Placed'
               OR S.status = 'Assigned');
    UPDATE Suborder
    SET status = 'Cancelled'
    WHERE suborder_id IN (SELECT suborder_id
                          FROM @CancelOrders);
    UPDATE Customer
    SET Customer.wallet_balance = Customer.wallet_balance + W.total_refund
    FROM Customer
         INNER JOIN
         (SELECT Cart.customer_id,
                 SUM(CASE WHEN X.amount < Payment.amount - Payment.refunded_amount THEN X.amount ELSE Payment.amount - Payment.refunded_amount END) AS total_refund
          FROM (SELECT order_id,
                       SUM(amount) AS amount
                FROM @CancelOrders
                GROUP BY order_id) AS X
               INNER JOIN
               Orders
               ON Orders.order_id = X.order_id
               INNER JOIN
               Cart
               ON Cart.cart_id = Orders.cart_id
               INNER JOIN
               Payment
               ON Payment.order_id = Orders.order_id
          WHERE Payment.method <> 'Cash'
          GROUP BY Cart.customer_id) AS W
         ON W.customer_id = Customer.customer_id;
    UPDATE Payment
    SET Payment.refunded_amount = Payment.refunded_amount + CASE WHEN X.amount < Payment.amount - Payment.refunded_amount THEN X.amount ELSE Payment.amount - Payment.refunded_amount END
    FROM Payment
         INNER JOIN
         (SELECT order_id,
                 SUM(amount) AS amount
          FROM @CancelOrders
          GROUP BY order_id) AS X
         ON X.order_id = Payment.order_id;
    UPDATE Orders
    SET Orders.status = CASE WHEN NOT EXISTS (SELECT *
                                              FROM SubOrder AS S
                                              WHERE S.order_id = Orders.order_id
                                                    AND S.status <> 'Cancelled') THEN 'Cancelled' WHEN NOT EXISTS (SELECT *
                                                                                                                   FROM SubOrder AS S
                                                                                                                   WHERE S.order_id = Orders.order_id
                                                                                                                         AND S.status NOT IN ('Cancelled', 'Delivered')) THEN 'Delivered' WHEN EXISTS (SELECT *
                                                                                                                                                                                                       FROM SubOrder AS S
                                                                                                                                                                                                       WHERE S.order_id = Orders.order_id
                                                                                                                                                                                                             AND S.status IN ('Picked Up', 'Delivered')) THEN 'In Progress' ELSE 'Placed' END
    FROM Orders
    WHERE Orders.order_id IN (SELECT order_id
                              FROM @CancelOrders);
    UPDATE V
    SET V.status = 'Unused'
    FROM Voucher AS V
         INNER JOIN
         Orders
         ON Orders.voucher_id = V.voucher_id
    WHERE Orders.status = 'Cancelled'
          AND Orders.order_id IN (SELECT order_id
                                  FROM @CancelOrders);
    UPDATE Orders
    SET voucher_id = NULL
    WHERE status = 'Cancelled'
          AND voucher_id IS NOT NULL
          AND order_id IN (SELECT order_id
                           FROM @CancelOrders);
    RETURN 0;
END
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE Reinstate_Business
@business_id INT, @super_admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT *
                   FROM ADMIN AS A
                   WHERE A.admin_id = @super_admin_id
                         AND A.role = 'Super Admin')
        BEGIN
            RETURN -3;
        END
    IF NOT EXISTS (SELECT *
                   FROM Business AS B
                   WHERE B.business_id = @business_id)
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM Business AS B
                   WHERE B.business_id = @business_id
                         AND B.status = 'Suspended')
        BEGIN
            RETURN -4;
        END
    UPDATE Business
    SET status = 'Active',
        suspension_reason = NULL
    WHERE business_id = @business_id;
    RETURN 0;
END
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE Create_Zone
@zone_name VARCHAR (50), @delivery_fee DECIMAL (10, 2), @super_admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT A.admin_id
                   FROM ADMIN AS A
                   WHERE A.admin_id = @super_admin_id
                         AND ROLE = 'Super Admin')
        BEGIN
            RETURN -3;
        END
    IF @zone_name IS NULL
       OR @delivery_fee IS NULL
       OR @delivery_fee < 0
        BEGIN
            RETURN -1;
        END
    IF EXISTS (SELECT Z.zone_name
               FROM ZONE AS Z
               WHERE Z.zone_name = @zone_name)
        BEGIN
            RETURN -2;
        END
    INSERT INTO Zone (zone_name, delivery_fee)
    VALUES          (@zone_name, @delivery_fee);
    RETURN 0;
END
GO

-- Nour Waleed Shehabeldin
CREATE PROCEDURE Update_Zone_Fee
@zone_id INT, @new_fee DECIMAL (10, 2), @super_admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT A.admin_id
                   FROM ADMIN AS A
                   WHERE A.admin_id = @super_admin_id
                         AND ROLE = 'Super Admin')
        BEGIN
            RETURN -3;
        END
    IF NOT EXISTS (SELECT Z.zone_id
                   FROM ZONE AS Z
                   WHERE Z.zone_id = @zone_id)
        BEGIN
            RETURN -1;
        END
    IF @new_fee IS NULL
       OR @new_fee < 0
        BEGIN
            RETURN -1;
        END
    UPDATE ZONE
    SET delivery_fee = @new_fee
    WHERE zone_id = @zone_id;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Assign_Admin_Zone
@admin_id INT, @zone_id INT, @super_admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN
                   WHERE admin_id = @super_admin_id
                         AND ROLE = 'Super Admin'
                         AND zone_id IS NULL)
        RETURN -3;
    IF @zone_id IS NULL
       OR NOT EXISTS (SELECT 1
                      FROM ZONE
                      WHERE zone_id = @zone_id)
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN
                   WHERE admin_id = @admin_id
                         AND ROLE = 'Zone Admin')
        RETURN -1;
    UPDATE ADMIN
    SET zone_id = @zone_id
    WHERE admin_id = @admin_id;
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Issue_Voucher
@customer_id INT, @promo_code VARCHAR (30), @is_percentage BIT, @amount DECIMAL (10, 2), @expiry_date DATE, @admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN
                   WHERE admin_id = @admin_id)
        RETURN -3;
    IF EXISTS (SELECT 1
               FROM Users
               WHERE user_id = @customer_id
                     AND account_status = 'Blacklisted')
        RETURN -3;
    IF @customer_id IS NULL
       OR @promo_code IS NULL
       OR @promo_code = ''
       OR @is_percentage IS NULL
       OR @amount IS NULL
       OR @expiry_date IS NULL
        RETURN -1;
    IF @amount <= 0
        RETURN -1;
    IF @is_percentage = 1
       AND (@amount < 1
            OR @amount > 100)
        RETURN -1;
    IF @expiry_date < CAST (GETDATE() AS DATE)
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM Customer
                   WHERE customer_id = @customer_id)
        RETURN -3;
    IF EXISTS (SELECT 1
               FROM Voucher
               WHERE promo_code = @promo_code)
        RETURN -2;
    INSERT INTO Voucher (promo_code, is_percentage, amount, expiry_date, status, customer_id)
    VALUES             (@promo_code, @is_percentage, @amount, @expiry_date, 'Unused', @customer_id);
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Cancel_Customer_Orders
@customer_id INT
AS
BEGIN
    UPDATE S
    SET S.status = 'Cancelled'
    FROM SubOrder AS S
         INNER JOIN
         Orders AS O
         ON O.order_id = S.order_id
         INNER JOIN
         Cart AS C
         ON C.cart_id = O.cart_id
    WHERE C.customer_id = @customer_id
          AND O.status <> 'Cancelled'
          AND S.status IN ('Placed', 'Assigned')
          AND NOT EXISTS (SELECT 1
                          FROM SubOrder AS S2
                          WHERE S2.order_id = O.order_id
                                AND S2.status IN ('Picked Up', 'Delivered'));
    DECLARE @refund AS DECIMAL (10, 2);
    SELECT @refund = SUM(P.amount - P.refunded_amount)
    FROM Orders AS O
         INNER JOIN
         Cart AS CA
         ON CA.cart_id = O.cart_id
         INNER JOIN
         Payment AS P
         ON P.order_id = O.order_id
    WHERE CA.customer_id = @customer_id
          AND O.status <> 'Cancelled'
          AND P.method <> 'Cash'
          AND NOT EXISTS (SELECT 1
                          FROM SubOrder AS S
                          WHERE S.order_id = O.order_id
                                AND S.status IN ('Picked Up', 'Delivered'));
    IF @refund IS NOT NULL
        UPDATE Customer
        SET wallet_balance = wallet_balance + @refund
        WHERE customer_id = @customer_id;
    UPDATE P
    SET P.refunded_amount = P.amount
    FROM Payment AS P
         INNER JOIN
         Orders AS O
         ON O.order_id = P.order_id
         INNER JOIN
         Cart AS C
         ON C.cart_id = O.cart_id
    WHERE C.customer_id = @customer_id
          AND O.status <> 'Cancelled'
          AND NOT EXISTS (SELECT 1
                          FROM SubOrder AS S
                          WHERE S.order_id = O.order_id
                                AND S.status IN ('Picked Up', 'Delivered'));
    UPDATE V
    SET V.status = 'Unused'
    FROM Voucher AS V
         INNER JOIN
         Orders AS O
         ON O.voucher_id = V.voucher_id
         INNER JOIN
         Cart AS C
         ON C.cart_id = O.cart_id
    WHERE C.customer_id = @customer_id
          AND O.status <> 'Cancelled'
          AND NOT EXISTS (SELECT 1
                          FROM SubOrder AS S
                          WHERE S.order_id = O.order_id
                                AND S.status IN ('Picked Up', 'Delivered'));
    UPDATE O
    SET O.voucher_id = NULL
    FROM Orders AS O
         INNER JOIN
         Cart AS C
         ON C.cart_id = O.cart_id
    WHERE C.customer_id = @customer_id
          AND O.status <> 'Cancelled'
          AND NOT EXISTS (SELECT 1
                          FROM SubOrder AS S
                          WHERE S.order_id = O.order_id
                                AND S.status IN ('Picked Up', 'Delivered'));
    UPDATE O
    SET O.status = 'Cancelled'
    FROM Orders AS O
         INNER JOIN
         Cart AS C
         ON C.cart_id = O.cart_id
    WHERE C.customer_id = @customer_id
          AND O.status <> 'Cancelled'
          AND NOT EXISTS (SELECT 1
                          FROM SubOrder AS S
                          WHERE S.order_id = O.order_id
                                AND S.status IN ('Picked Up', 'Delivered'));
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Blacklist_Customer
@customer_id INT, @admin_id INT, @reason VARCHAR (255)
AS
BEGIN
    IF @reason IS NULL
       OR @reason = ''
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN AS A
                        INNER JOIN
                        Users AS U
                        ON U.user_id = A.admin_id
                   WHERE A.admin_id = @admin_id
                         AND U.account_status = 'Active')
        RETURN -3;
    IF NOT EXISTS (SELECT 1
                   FROM Customer
                   WHERE customer_id = @customer_id)
        RETURN -3;
    IF NOT EXISTS (SELECT 1
                   FROM ADMIN AS A
                   WHERE A.admin_id = @admin_id
                         AND (A.role = 'Super Admin'
                              OR (A.role = 'Zone Admin'
                                  AND EXISTS (SELECT 1
                                              FROM Address AS D
                                              WHERE D.customer_id = @customer_id
                                                    AND D.zone_id = A.zone_id))))
        RETURN -3;
    IF EXISTS (SELECT 1
               FROM Users
               WHERE user_id = @customer_id
                     AND account_status = 'Blacklisted')
        RETURN -4;
    DECLARE @result AS INT;
    EXECUTE @result = Cancel_Customer_Orders @customer_id;
    IF @result <> 0
        RETURN @result;
    UPDATE Users
    SET account_status = 'Blacklisted'
    WHERE user_id = @customer_id;
    INSERT INTO Blacklist (customer_id, admin_id, reason)
    VALUES               (@customer_id, @admin_id, @reason);
    DELETE Voucher
    WHERE customer_id = @customer_id
          AND status = 'Unused';
    RETURN 0;
END
GO

-- Lama Tamer
CREATE PROCEDURE Lift_Customer_Blacklist
@customer_id INT, @admin_id INT
AS
BEGIN
    IF NOT EXISTS (SELECT 1
                   FROM Blacklist
                   WHERE customer_id = @customer_id)
        RETURN -4;
    IF NOT EXISTS (SELECT 1
                   FROM Blacklist
                   WHERE customer_id = @customer_id
                         AND admin_id = @admin_id)
        RETURN -3;
    DELETE Blacklist
    WHERE customer_id = @customer_id;
    UPDATE Users
    SET account_status = 'Active'
    WHERE user_id = @customer_id;
    RETURN 0;
END
GO

-- Nour Waleed Shehabeldin
CREATE FUNCTION dbo.ZoneOrderReport
(@zone_id INT, @from_date DATE, @to_date DATE)
RETURNS TABLE 
AS
RETURN 
    (SELECT O.zone_id,
            Z.zone_name,
            COUNT(DISTINCT O.order_id) AS number_of_orders,
            (SELECT AVG(O2.total_amount)
             FROM Orders AS O2
             WHERE O2.status <> 'Cancelled'
                   AND CAST (O2.order_date AS DATE) >= @from_date
                   AND CAST (O2.order_date AS DATE) <= @to_date
                   AND O2.zone_id = @zone_id) AS avg_order_total,
            SUM(S.total_price * 0.10) AS platform_commission
     FROM Orders AS O
          INNER JOIN
          ZONE AS Z
          ON O.zone_id = Z.zone_id
          INNER JOIN
          SubOrder AS S
          ON S.order_id = O.order_id
     WHERE S.status <> 'Cancelled'
           AND O.status <> 'Cancelled'
           AND CAST (O.order_date AS DATE) >= @from_date
           AND CAST (O.order_date AS DATE) <= @to_date
           AND O.zone_id = @zone_id
     GROUP BY O.zone_id, Z.zone_name)
GO

-- Gamila
CREATE FUNCTION dbo.TopRiders
(@from_date DATE, @to_date DATE)
RETURNS TABLE 
AS
RETURN 
    (SELECT TOP 5 count(b.rider_id) + 1 AS rider_rank,
                  a.rider_id,
                  u.first_name + ' ' + u.last_name AS rider_name,
                  a.completed_delivery_count
     FROM (SELECT d.rider_id,
                  count(*) AS completed_delivery_count
           FROM delivery AS d
                INNER JOIN
                suborder AS s
                ON d.suborder_id = s.suborder_id
           WHERE s.status = 'delivered'
                 AND d.delivered_at >= @from_date
                 AND d.delivered_at < dateadd(DAY, 1, @to_date)
           GROUP BY rider_id) AS a
          INNER JOIN
          users AS u
          ON a.rider_id = u.user_id
          LEFT OUTER JOIN
          (SELECT d.rider_id,
                  count(*) AS completed_delivery_count
           FROM delivery AS d
                INNER JOIN
                suborder AS s
                ON d.suborder_id = s.suborder_id
           WHERE s.status = 'delivered'
                 AND d.delivered_at >= @from_date
                 AND d.delivered_at < dateadd(DAY, 1, @to_date)
           GROUP BY rider_id) AS b
          ON b.completed_delivery_count > a.completed_delivery_count
             OR (b.completed_delivery_count = a.completed_delivery_count
                 AND b.rider_id < a.rider_id)
     WHERE @from_date IS NOT NULL
           AND @to_date IS NOT NULL
           AND @from_date <= @to_date
     GROUP BY a.rider_id, u.first_name, u.last_name, a.completed_delivery_count
     ORDER BY a.completed_delivery_count DESC, a.rider_id ASC)
GO

-- Nour Waleed Shehabeldin
CREATE FUNCTION dbo.Daily_Revenue_Report
(@report_date DATE)
RETURNS TABLE 
AS
RETURN 
    (SELECT Z.zone_name,
            CASE WHEN R.business_id IS NOT NULL THEN 'Restaurant' WHEN P.business_id IS NOT NULL THEN 'Pharmacy' END AS business_type,
            COUNT(S.suborder_id) AS number_of_suborders,
            SUM(S.total_price) AS gross_sales,
            SUM(S.delivery_fee) AS delivery_fees,
            (SUM(S.total_price) * 0.10) AS platform_commission
     FROM Orders AS O
          INNER JOIN
          Suborder AS S
          ON S.order_id = O.order_id
          INNER JOIN
          ZONE AS Z
          ON Z.zone_id = O.zone_id
          LEFT OUTER JOIN
          Restaurant AS R
          ON R.business_id = S.business_id
          LEFT OUTER JOIN
          Pharmacy AS P
          ON P.business_id = S.business_id
     WHERE S.status <> 'Cancelled'
           AND CAST (O.order_date AS DATE) = @report_date
     GROUP BY Z.zone_name, CASE WHEN R.business_id IS NOT NULL THEN 'Restaurant' WHEN P.business_id IS NOT NULL THEN 'Pharmacy' END)
GO

-- Abdelmonem Walid Mohamed
CREATE PROCEDURE dbo.Register_Business
@partner_id INT, @name VARCHAR (100), @description VARCHAR (255), @link_website VARCHAR (255), @zone_id INT, @opening_hour TIME, @closing_hour TIME, @expected_delivery_time INT, @phone CHAR (11), @business_type VARCHAR (20), @cuisine_type VARCHAR (50), @food_category VARCHAR (50), @pharmacy_type VARCHAR (50)
AS
BEGIN
    IF (@name IS NULL
        OR @name = '')
       OR @opening_hour IS NULL
       OR @closing_hour IS NULL
       OR @expected_delivery_time IS NULL
       OR @expected_delivery_time <= 0
       OR @phone IS NULL
       OR LEN(@phone) <> 11
       OR @phone LIKE '%[^0-9]%'
       OR @business_type IS NULL
       OR @business_type NOT IN ('Restaurant', 'Pharmacy')
        RETURN -1;
    IF (@business_type = 'Restaurant'
        AND ((@cuisine_type IS NULL
              OR @cuisine_type = '')
             OR (@food_category IS NULL
                 OR @food_category = '')
             OR @pharmacy_type IS NOT NULL))
       OR (@business_type = 'Pharmacy'
           AND ((@pharmacy_type IS NULL
                 OR @pharmacy_type = '')
                OR @cuisine_type IS NOT NULL
                OR @food_category IS NOT NULL))
        RETURN -1;
    BEGIN TRY
        IF NOT EXISTS (SELECT *
                       FROM dbo.Partner
                       WHERE partner_id = @partner_id)
            BEGIN
                RETURN -3;
            END
        IF NOT EXISTS (SELECT *
                       FROM dbo.Zone
                       WHERE zone_id = @zone_id)
            BEGIN
                RETURN -1;
            END
        DECLARE @business_id AS INT, @status AS VARCHAR (20);
        SELECT @business_id = business_id,
               @status = status
        FROM dbo.Business
        WHERE partner_id = @partner_id;
        IF @business_id IS NOT NULL
           AND @status <> 'Rejected'
            BEGIN
                RETURN -2;
            END
        IF @business_id IS NULL
            BEGIN
                INSERT INTO dbo.Business (name, description, link_website, opening_hour, closing_hour, expected_delivery_time, status, suspension_reason, partner_id, zone_id)
                VALUES                  (@name, @description, @link_website, @opening_hour, @closing_hour, @expected_delivery_time, 'Pending', NULL, @partner_id, @zone_id);
                SELECT @business_id = business_id
                FROM dbo.Business
                WHERE partner_id = @partner_id;
            END
        ELSE
            BEGIN
                DELETE dbo.Business_Phone
                WHERE business_id = @business_id;
                DELETE dbo.Restaurant
                WHERE business_id = @business_id;
                DELETE dbo.Pharmacy
                WHERE business_id = @business_id;
                UPDATE dbo.Business
                SET name = @name,
                    description = @description,
                    link_website = @link_website,
                    opening_hour = @opening_hour,
                    closing_hour = @closing_hour,
                    expected_delivery_time = @expected_delivery_time,
                    status = 'Pending',
                    suspension_reason = NULL,
                    zone_id = @zone_id
                WHERE business_id = @business_id;
            END
        INSERT INTO dbo.Business_Phone (business_id, phone)
        VALUES                        (@business_id, @phone);
        IF @business_type = 'Restaurant'
            INSERT INTO dbo.Restaurant (business_id, cuisine_type, food_category)
            VALUES                    (@business_id, @cuisine_type, @food_category);
        ELSE
            INSERT INTO dbo.Pharmacy (business_id, pharmacy_type)
            VALUES                  (@business_id, @pharmacy_type);
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF ERROR_NUMBER() IN (2601, 2627)
            RETURN -2;
        RETURN -1;
    END CATCH
END
GO

-- Abdelmonem Walid Mohamed
CREATE PROCEDURE dbo.Update_Business_Info
@business_id INT, @opening_hour TIME, @closing_hour TIME, @phone CHAR (11), @link_website VARCHAR (255)
AS
BEGIN
    IF @opening_hour IS NULL
       OR @closing_hour IS NULL
       OR @phone IS NULL
       OR LEN(@phone) <> 11
       OR @phone LIKE '%[^0-9]%'
        RETURN -1;
    BEGIN TRY
        IF NOT EXISTS (SELECT *
                       FROM dbo.Business
                       WHERE business_id = @business_id)
            BEGIN
                RETURN -1;
            END
        IF EXISTS (SELECT *
                   FROM dbo.Business_Phone
                   WHERE business_id = @business_id
                         AND phone = @phone)
            BEGIN
                RETURN -2;
            END
        UPDATE dbo.Business
        SET opening_hour = @opening_hour,
            closing_hour = @closing_hour,
            link_website = @link_website
        WHERE business_id = @business_id;
        INSERT INTO dbo.Business_Phone (business_id, phone)
        VALUES                        (@business_id, @phone);
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF ERROR_NUMBER() IN (2601, 2627)
            RETURN -2;
        RETURN -1;
    END CATCH
END
GO

-- Abdelmonem Walid Mohamed
CREATE PROCEDURE dbo.Upsert_Product
@business_id INT, @product_id INT, @name VARCHAR (100), @description VARCHAR (255), @category VARCHAR (50), @price DECIMAL (10, 2), @is_available BIT
AS
BEGIN
    IF (@name IS NULL
        OR @name = '')
       OR (@category IS NULL
           OR @category = '')
       OR @price IS NULL
       OR @price <= 0
       OR @is_available IS NULL
        RETURN -1;
    BEGIN TRY
        DECLARE @status AS VARCHAR (20);
        SELECT @status = status
        FROM dbo.Business
        WHERE business_id = @business_id;
        IF @status IS NULL
            BEGIN
                RETURN -1;
            END
        IF @status = 'Suspended'
            BEGIN
                RETURN -4;
            END
        IF @product_id IS NULL
            INSERT INTO dbo.Product (name, description, category, price, discount_amount, is_available, business_id)
            VALUES                 (@name, @description, @category, @price, 0, @is_available, @business_id);
        ELSE
            BEGIN
                IF NOT EXISTS (SELECT *
                               FROM dbo.Product
                               WHERE product_id = @product_id
                                     AND business_id = @business_id)
                    BEGIN
                        RETURN -3;
                    END
                IF EXISTS (SELECT *
                           FROM dbo.Product
                           WHERE product_id = @product_id
                                 AND discount_amount > 0.5 * @price)
                    BEGIN
                        RETURN -1;
                    END
                UPDATE dbo.Product
                SET name = @name,
                    description = @description,
                    category = @category,
                    price = @price,
                    is_available = @is_available
                WHERE product_id = @product_id
                      AND business_id = @business_id;
            END
        RETURN 0;
    END TRY
    BEGIN CATCH
        RETURN -1;
    END CATCH
END
GO

-- Abdelmonem Walid Mohamed
CREATE PROCEDURE dbo.Toggle_Product_Status
@product_id INT, @is_available BIT
AS
BEGIN
    IF @is_available IS NULL
        RETURN -1;
    BEGIN TRY
        DECLARE @business_id AS INT, @status AS VARCHAR (20);
        SELECT @business_id = business_id
        FROM dbo.Product
        WHERE product_id = @product_id;
        IF @business_id IS NULL
            BEGIN
                RETURN -1;
            END
        SELECT @status = status
        FROM dbo.Business
        WHERE business_id = @business_id;
        IF @is_available = 1
           AND @status = 'Suspended'
            BEGIN
                RETURN -4;
            END
        UPDATE dbo.Product
        SET is_available = @is_available
        WHERE product_id = @product_id;
        RETURN 0;
    END TRY
    BEGIN CATCH
        RETURN -1;
    END CATCH
END
GO

-- Abdelmonem Walid Mohamed
CREATE PROCEDURE dbo.Set_Product_Promotion
@product_id INT, @discount_amount DECIMAL (10, 2)
AS
BEGIN
    IF @discount_amount IS NULL
       OR @discount_amount < 0
        RETURN -1;
    BEGIN TRY
        IF NOT EXISTS (SELECT *
                       FROM dbo.Product
                       WHERE product_id = @product_id)
            RETURN -1;
        IF EXISTS (SELECT *
                   FROM dbo.Product
                   WHERE product_id = @product_id
                         AND @discount_amount > 0.5 * price)
            RETURN -1;
        UPDATE dbo.Product
        SET discount_amount = @discount_amount
        WHERE product_id = @product_id;
        RETURN 0;
    END TRY
    BEGIN CATCH
        RETURN -1;
    END CATCH
END
GO

-- Abdelmonem Walid Mohamed
CREATE FUNCTION dbo.BusinessSalesReport
(@business_id INT, @from_date DATE, @to_date DATE)
RETURNS TABLE 
AS
RETURN 
    (SELECT p.product_id,
            p.name AS product_name,
            SUM(ci.quantity) AS units_sold,
            CAST (SUM(ci.quantity * ci.unit_price) AS DECIMAL (10, 2)) AS revenue_per_product
     FROM dbo.Orders AS o
          INNER JOIN
          dbo.SubOrder AS so
          ON so.order_id = o.order_id
          INNER JOIN
          dbo.CartItem AS ci
          ON ci.cart_id = o.cart_id
          INNER JOIN
          dbo.Product AS p
          ON p.product_id = ci.product_id
             AND p.business_id = so.business_id
     WHERE so.business_id = @business_id
           AND so.status <> 'Cancelled'
           AND @from_date <= @to_date
           AND o.order_date >= @from_date
           AND CAST (o.order_date AS DATE) <= @to_date
     GROUP BY p.product_id, p.name)
GO

-- Gamila
CREATE FUNCTION dbo.BusinessFeedbackOverview
(@business_id INT)
RETURNS TABLE 
AS
RETURN 
    (SELECT avg(CAST (f.rating AS DECIMAL (10, 2))) AS avg_rating,
            count(f.feedback_id) AS number_of_feedbacks,
            (SELECT count(*)
             FROM suborder AS s
                  INNER JOIN
                  feedback AS f
                  ON s.suborder_id = f.suborder_id
             WHERE s.business_id = b.business_id
                   AND f.rating = 5) AS five_star,
            (SELECT count(*)
             FROM suborder AS s
                  INNER JOIN
                  feedback AS f
                  ON s.suborder_id = f.suborder_id
             WHERE s.business_id = b.business_id
                   AND f.rating = 4) AS four_star,
            (SELECT count(*)
             FROM suborder AS s
                  INNER JOIN
                  feedback AS f
                  ON s.suborder_id = f.suborder_id
             WHERE s.business_id = b.business_id
                   AND f.rating = 3) AS three_star,
            (SELECT count(*)
             FROM suborder AS s
                  INNER JOIN
                  feedback AS f
                  ON s.suborder_id = f.suborder_id
             WHERE s.business_id = b.business_id
                   AND f.rating = 2) AS two_star,
            (SELECT count(*)
             FROM suborder AS s
                  INNER JOIN
                  feedback AS f
                  ON s.suborder_id = f.suborder_id
             WHERE s.business_id = b.business_id
                   AND f.rating = 1) AS one_star
     FROM business AS b
          LEFT OUTER JOIN
          suborder AS s
          ON b.business_id = s.business_id
          LEFT OUTER JOIN
          feedback AS f
          ON s.suborder_id = f.suborder_id
     WHERE b.business_id = @business_id
     GROUP BY b.business_id)
GO

-- BERRY
CREATE PROCEDURE Add_Customer_Address
@customer_id INT, @description VARCHAR (150), @zone_id INT
AS
BEGIN
    IF @customer_id IS NULL
       OR @description IS NULL
       OR @zone_id IS NULL
        RETURN -1;
    IF @description = ''
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM Customer
                   WHERE customer_id = @customer_id)
        RETURN -1;
    IF NOT EXISTS (SELECT 1
                   FROM ZONE
                   WHERE zone_id = @zone_id)
        RETURN -1;
    UPDATE Address
    SET is_active = 0
    WHERE customer_id = @customer_id;
    INSERT INTO Address (description, is_active, customer_id, zone_id)
    VALUES             (@description, 1, @customer_id, @zone_id);
    RETURN 0;
END
GO

-- BERRY
CREATE PROCEDURE Update_Delete_Customer_Address
@customer_id INT, @address_id INT, @description VARCHAR (150), @zone_id INT, @action VARCHAR (20)
AS
BEGIN
    IF @customer_id IS NULL
       OR @address_id IS NULL
       OR @action IS NULL
       OR @action NOT IN ('Update', 'Delete')
        RETURN -1;
    IF @action = 'Update'
        BEGIN
            IF @description IS NULL
                RETURN -1;
            IF @description = ''
                RETURN -1;
            IF @zone_id IS NULL
                RETURN -1;
            IF NOT EXISTS (SELECT address_id
                           FROM Address
                           WHERE address_id = @address_id)
                RETURN -1;
            IF NOT EXISTS (SELECT 1
                           FROM ZONE
                           WHERE zone_id = @zone_id)
                RETURN -1;
            IF NOT EXISTS (SELECT address_id
                           FROM Address
                           WHERE customer_id = @customer_id
                                 AND address_id = @address_id)
                RETURN -3;
            IF EXISTS (SELECT address_id
                       FROM Cart AS c
                            INNER JOIN
                            Orders AS o
                            ON c.cart_id = o.cart_id
                       WHERE address_id = @address_id
                             AND (o.status = 'Placed'
                                  OR o.status = 'In Progress'))
                RETURN -4;
            UPDATE Address
            SET Zone_id = @zone_id
            WHERE address_id = @address_id;
            UPDATE Address
            SET description = @description
            WHERE address_id = @address_id;
            RETURN 0;
        END
    IF @action = 'Delete'
        BEGIN
            IF NOT EXISTS (SELECT address_id
                           FROM Address
                           WHERE address_id = @address_id)
                RETURN -1;
            IF NOT EXISTS (SELECT address_id
                           FROM Address
                           WHERE customer_id = @customer_id
                                 AND address_id = @address_id)
                RETURN -3;
            IF EXISTS (SELECT c.address_id
                       FROM CART AS c
                       WHERE c.address_id = @address_id)
                RETURN -4;
            IF EXISTS (SELECT address_id
                       FROM Cart AS c
                            INNER JOIN
                            Orders AS o
                            ON c.cart_id = o.cart_id
                       WHERE address_id = @address_id
                             AND (o.status = 'Placed'
                                  OR o.status = 'In Progress'))
                RETURN -4;
            DECLARE @was_active AS BIT, @next_id AS INT;
            SELECT @was_active = is_active
            FROM Address
            WHERE address_id = @address_id;
            DELETE Address
            WHERE address_id = @address_id;
            IF @was_active = 1
                BEGIN
                    SELECT @next_id = MIN(address_id)
                    FROM Address
                    WHERE customer_id = @customer_id;
                    IF @next_id IS NOT NULL
                        EXECUTE Change_Active_Address @customer_id, @next_id;
                END
            RETURN 0;
        END
END
GO

-- BERRY
CREATE PROCEDURE Change_Active_Address
@customer_id INT, @new_address_id INT
AS
BEGIN
    IF @customer_id IS NULL
       OR @new_address_id IS NULL
        RETURN -1;
    IF NOT EXISTS (SELECT customer_id
                   FROM Address
                   WHERE address_id = @new_address_id
                         AND customer_id = @customer_id)
        RETURN -3;
    UPDATE Address
    SET is_active = 0
    WHERE customer_id = @customer_id
          AND address_id != @new_Address_id;
    UPDATE Address
    SET is_active = 1
    WHERE customer_id = @customer_id
          AND address_id = @new_Address_id;
    RETURN 0;
END
GO

-- BERRY
CREATE PROCEDURE Add_Card
@customer_id INT, @card_no CHAR (16), @card_holder_name VARCHAR (100), @expiration_date DATE
AS
BEGIN
    IF @customer_id IS NULL
        RETURN -1;
    IF @card_holder_name IS NULL
        RETURN -1;
    IF @expiration_date IS NULL
        RETURN -1;
    IF @card_no IS NULL
       OR LEN(@card_no) != 16
        RETURN -1;
    IF @card_holder_name = ''
        RETURN -1;
    IF @card_no LIKE '%[^0-9]%'
        RETURN -1;
    IF NOT EXISTS (SELECT customer_id
                   FROM Customer
                   WHERE Customer_id = @customer_id)
        RETURN -1;
    IF @expiration_date < CAST (GETDATE() AS DATE)
        RETURN -1;
    IF EXISTS (SELECT card_no
               FROM Card
               WHERE Customer_id = @customer_id
                     AND card_no = @card_no)
        RETURN -2;
    INSERT INTO CARD (card_no, card_holder_name, expiration_date, Customer_id)
    VALUES          (@card_no, @card_holder_name, @expiration_date, @customer_id);
    RETURN 0;
END
GO

-- BERRY
CREATE PROCEDURE Create_Cart
@customer_id INT
AS
BEGIN
    IF @customer_id IS NULL
        RETURN -1;
    IF NOT EXISTS (SELECT customer_id
                   FROM Customer
                   WHERE customer_id = @customer_id)
        RETURN -1;
    IF EXISTS (SELECT customer_id
               FROM Blacklist
               WHERE customer_id = @customer_id)
        RETURN -3;
    DECLARE @d AS INT;
    SELECT @d = a.address_id
    FROM Customer AS c
         INNER JOIN
         Address AS a
         ON c.customer_id = a.customer_id
    WHERE a.is_active = 1
          AND c.customer_id = @customer_id;
    IF @d IS NULL
        RETURN -4;
    IF EXISTS (SELECT c.cart_id
               FROM Cart AS c
               WHERE c.address_id = @d
                     AND c.status = 'Active')
        RETURN -2;
    INSERT INTO Cart (status, created_at, customer_id, address_id)
    VALUES          ('Active', GETDATE(), @customer_id, @d);
    RETURN 0;
END
GO

-- BERRY
CREATE PROCEDURE Add_To_Cart
@cart_id INT, @product_id INT, @quantity INT, @notes VARCHAR (255)
AS
BEGIN
    IF @cart_id IS NULL
       OR @product_id IS NULL
       OR @quantity IS NULL
        RETURN -1;
    IF NOT EXISTS (SELECT product_id
                   FROM Product
                   WHERE product_id = @product_id)
        RETURN -1;
    IF @quantity <= 0
        RETURN -1;
    IF @quantity > 10
        RETURN -6;
    IF NOT EXISTS (SELECT cart_id
                   FROM Cart
                   WHERE cart_id = @cart_id
                         AND status = 'Active')
        RETURN -4;
    IF NOT EXISTS (SELECT c.cart_id
                   FROM Cart AS c
                        INNER JOIN
                        Address AS a
                        ON c.customer_id = a.customer_id
                   WHERE c.cart_id = @cart_id
                         AND c.address_id = a.address_id
                         AND a.is_active = 1)
        RETURN -4;
    DECLARE @p AS INT, @q AS INT, @n AS VARCHAR (255);
    IF NOT EXISTS (SELECT a.zone_id
                   FROM Cart AS c
                        INNER JOIN
                        Address AS a
                        ON c.address_id = a.address_id
                        INNER JOIN
                        Business AS b
                        ON a.zone_id = b.zone_id
                        INNER JOIN
                        Product AS p
                        ON p.business_id = b.business_id
                   WHERE p.product_id = @product_id
                         AND b.zone_id = a.zone_id
                         AND a.address_id = c.address_id
                         AND c.cart_id = @cart_id)
        RETURN -5;
    IF NOT EXISTS (SELECT 1
                   FROM Product AS p
                        INNER JOIN
                        Business AS b
                        ON b.business_id = p.business_id
                   WHERE p.product_id = @product_id
                         AND p.is_available = 1
                         AND b.status = 'Active')
        RETURN -4;
    SELECT @q = quantity,
           @n = notes
    FROM CartItem
    WHERE cart_id = @cart_id
          AND product_id = @product_id;
    BEGIN
        IF @q IS NOT NULL
            BEGIN
                IF @q + @quantity > 10
                    RETURN -6;
                UPDATE CartItem
                SET quantity = quantity + @quantity,
                    notes = ISNULL(@notes, notes)
                WHERE cart_id = @cart_id
                      AND product_id = @product_id;
                RETURN 0;
            END
        INSERT INTO CartItem (cart_id, product_id, quantity, notes)
        VALUES              (@cart_id, @product_id, @quantity, @notes);
        RETURN 0;
    END
END
GO

-- BERRY
CREATE PROCEDURE Remove_From_Cart
@cart_id INT, @product_id INT
AS
BEGIN
    IF @cart_id IS NULL
       OR @product_id IS NULL
        RETURN -1;
    IF NOT EXISTS (SELECT cart_id
                   FROM Cart
                   WHERE cart_id = @cart_id
                         AND status = 'Active')
        RETURN -4;
    IF NOT EXISTS (SELECT c.cart_id
                   FROM Cart AS c
                        INNER JOIN
                        Address AS a
                        ON c.address_id = a.address_id
                   WHERE c.cart_id = @cart_id
                         AND a.is_active = 1)
        RETURN -4;
    IF NOT EXISTS (SELECT cart_id
                   FROM CartItem
                   WHERE cart_id = @cart_id
                         AND product_id = @product_id)
        RETURN -9;
    DELETE CartItem
    WHERE cart_id = @cart_id
          AND product_id = @product_id;
    RETURN 0;
END
GO

-- BERRY
CREATE FUNCTION Calculate_Voucher_Discount
(@voucher_id INT, @order_subtotal DECIMAL (10, 2))
RETURNS DECIMAL (10, 2)
AS
BEGIN
    IF @voucher_id IS NULL
        RETURN 0.0;
    IF @order_subtotal IS NULL
       OR @order_subtotal < 0
        RETURN -1.00;
    IF NOT EXISTS (SELECT v.voucher_id
                   FROM Voucher AS v
                   WHERE v.voucher_id = @voucher_id)
        RETURN 0.0;
    IF EXISTS (SELECT v.voucher_id
               FROM Voucher AS v
               WHERE v.voucher_id = @voucher_id
                     AND (expiry_date < CAST (GETDATE() AS DATE)
                          OR status = 'Used'))
        RETURN 0.0;
    DECLARE @perc AS INT, @am AS DECIMAL (10, 2);
    SELECT @perc = v.is_percentage,
           @am = v.amount
    FROM Voucher AS v
    WHERE v.voucher_id = @voucher_id;
    IF @perc = 1
        BEGIN
            IF @am > 100
                RETURN @order_subtotal;
            RETURN @order_subtotal * (@am / 100);
        END
    ELSE
        IF @am > @order_subtotal
            RETURN @order_subtotal;
    RETURN @am;
END
GO

-- BERRY
CREATE PROCEDURE Checkout_Cart
@cart_id INT, @voucher_id INT=NULL, @payment_method VARCHAR (20), @card_id INT=NULL
AS
BEGIN
    IF @cart_id IS NULL
        RETURN -1;
    DECLARE @customer_id AS INT, @address_id AS INT, @cart_status AS VARCHAR (20);
    SELECT @customer_id = customer_id,
           @address_id = address_id,
           @cart_status = status
    FROM Cart
    WHERE cart_id = @cart_id;
    IF @customer_id IS NULL
       OR @cart_status <> 'Active'
        RETURN -4;
    IF EXISTS (SELECT customer_id
               FROM Blacklist
               WHERE customer_id = @customer_id)
        RETURN -3;
    IF NOT EXISTS (SELECT address_id
                   FROM Address
                   WHERE address_id = @address_id
                         AND customer_id = @customer_id
                         AND is_active = 1)
        RETURN -4;
    IF NOT EXISTS (SELECT cart_id
                   FROM CartItem
                   WHERE cart_id = @cart_id)
        RETURN -9;
    IF @payment_method IS NULL
       OR @payment_method NOT IN ('Cash', 'Card', 'Wallet')
        RETURN -1;
    DECLARE @zone_id AS INT, @fee AS DECIMAL (10, 2);
    SELECT @zone_id = a.zone_id,
           @fee = z.delivery_fee
    FROM Address AS a
         INNER JOIN
         ZONE AS z
         ON a.zone_id = z.zone_id
    WHERE a.address_id = @address_id;
    IF EXISTS (SELECT cart_id
               FROM CartItem AS ci
                    INNER JOIN
                    Product AS p
                    ON ci.product_id = p.product_id
                    INNER JOIN
                    Business AS b
                    ON p.business_id = b.business_id
               WHERE ci.cart_id = @cart_id
                     AND (p.is_available = 0
                          OR b.status <> 'Active'))
        RETURN -4;
    IF EXISTS (SELECT cart_id
               FROM CartItem AS ci
                    INNER JOIN
                    Product AS p
                    ON ci.product_id = p.product_id
                    INNER JOIN
                    Business AS b
                    ON p.business_id = b.business_id
               WHERE ci.cart_id = @cart_id
                     AND b.zone_id <> @zone_id)
        RETURN -5;
    DECLARE @now AS TIME = CAST (GETDATE() AS TIME);
    IF EXISTS (SELECT 1
               FROM CartItem AS ci
                    INNER JOIN
                    Product AS p
                    ON ci.product_id = p.product_id
                    INNER JOIN
                    Business AS b
                    ON p.business_id = b.business_id
               WHERE ci.cart_id = @cart_id
                     AND NOT (b.opening_hour = b.closing_hour
                              OR (b.opening_hour < b.closing_hour
                                  AND @now >= b.opening_hour
                                  AND @now < b.closing_hour)
                              OR (b.opening_hour > b.closing_hour
                                  AND (@now >= b.opening_hour
                                       OR @now < b.closing_hour))))
        RETURN -4;
    DECLARE @subtotal AS DECIMAL (10, 2);
    SELECT @subtotal = SUM(ci.quantity * (p.price - p.discount_amount))
    FROM CartItem AS ci
         INNER JOIN
         Product AS p
         ON ci.product_id = p.product_id
    WHERE ci.cart_id = @cart_id;
    DECLARE @business_count AS INT;
    SELECT @business_count = COUNT(DISTINCT p.business_id)
    FROM CartItem AS ci
         INNER JOIN
         Product AS p
         ON ci.product_id = p.product_id
    WHERE ci.cart_id = @cart_id;
    DECLARE @discount AS DECIMAL (10, 2) = 0;
    IF @voucher_id IS NOT NULL
        BEGIN
            IF NOT EXISTS (SELECT voucher_id
                           FROM Voucher
                           WHERE voucher_id = @voucher_id
                                 AND customer_id = @customer_id)
                RETURN -3;
            IF NOT EXISTS (SELECT voucher_id
                           FROM Voucher
                           WHERE voucher_id = @voucher_id
                                 AND customer_id = @customer_id
                                 AND expiry_date >= CAST (GETDATE() AS DATE))
                RETURN -1;
            IF NOT EXISTS (SELECT voucher_id
                           FROM Voucher
                           WHERE voucher_id = @voucher_id
                                 AND customer_id = @customer_id
                                 AND status = 'Unused')
                RETURN -4;
            SET @discount = dbo.Calculate_Voucher_Discount(@voucher_id, @subtotal);
            IF @discount < 0
                SET @discount = 0;
        END
    DECLARE @total AS DECIMAL (10, 2) = @subtotal + @fee * @business_count - @discount;
    IF @payment_method = 'Wallet'
        BEGIN
            IF (SELECT wallet_balance
                FROM Customer
                WHERE customer_id = @customer_id) < @total
                RETURN -7;
        END
    ELSE
        IF @payment_method = 'Card'
            BEGIN
                IF @card_id IS NULL
                   OR NOT EXISTS (SELECT 1
                                  FROM Card
                                  WHERE card_id = @card_id
                                        AND customer_id = @customer_id
                                        AND expiration_date >= CAST (GETDATE() AS DATE))
                    RETURN -7;
            END
    IF @payment_method != 'Card'
        SET @card_id = NULL;
    IF NOT EXISTS (SELECT rider_id
                   FROM Rider AS r
                        INNER JOIN
                        Users AS u
                        ON u.user_id = r.rider_id
                           AND u.account_status = 'Active'
                   WHERE r.zone_id = @zone_id
                         AND r.is_available = 1)
        RETURN -8;
    UPDATE ci
    SET ci.unit_price = p.price - p.discount_amount
    FROM CartItem AS ci
         INNER JOIN
         Product AS p
         ON ci.product_id = p.product_id
    WHERE ci.cart_id = @cart_id;
    INSERT INTO Orders (order_date, status, discount_amount, total_amount, cart_id, zone_id, voucher_id)
    VALUES            (GETDATE(), 'Placed', @discount, @total, @cart_id, @zone_id, @voucher_id);
    DECLARE @order_id AS INT;
    SELECT @order_id = order_id
    FROM Orders
    WHERE cart_id = @cart_id;
    INSERT INTO SubOrder (status, total_price, delivery_fee, order_id, business_id)
    SELECT 'Placed',
           SUM(ci.quantity * ci.unit_price),
           @fee,
           @order_id,
           p.business_id
    FROM CartItem AS ci
         INNER JOIN
         Product AS p
         ON ci.product_id = p.product_id
    WHERE ci.cart_id = @cart_id
    GROUP BY p.business_id
    ORDER BY p.business_id;
    DECLARE @suborder_id AS INT, @rider_id AS INT;
    WHILE EXISTS (SELECT 1
                  FROM SubOrder
                  WHERE order_id = @order_id
                        AND status = 'Placed')
        BEGIN
            SELECT @suborder_id = MIN(suborder_id)
            FROM SubOrder
            WHERE order_id = @order_id
                  AND status = 'Placed';
            SET @rider_id = NULL;
            SELECT TOP 1 @rider_id = r.rider_id
            FROM Rider AS r
                 INNER JOIN
                 Users AS u
                 ON u.user_id = r.rider_id
                    AND u.account_status = 'Active'
                 LEFT OUTER JOIN
                 (SELECT d.rider_id,
                         d.delivery_id
                  FROM Delivery AS d
                       INNER JOIN
                       SubOrder AS s
                       ON s.suborder_id = d.suborder_id
                  WHERE s.status IN ('Assigned', 'Picked Up')) AS act
                 ON act.rider_id = r.rider_id
            WHERE r.zone_id = @zone_id
                  AND r.is_available = 1
            GROUP BY r.rider_id
            ORDER BY COUNT(act.delivery_id), r.rider_id;
            INSERT INTO Delivery (assigned_at, suborder_id, rider_id)
            VALUES              (GETDATE(), @suborder_id, @rider_id);
            UPDATE SubOrder
            SET status = 'Assigned'
            WHERE suborder_id = @suborder_id;
        END
    INSERT INTO Payment (amount, currency, METHOD, transaction_date, refunded_amount, order_id, card_id)
    VALUES             (@total, 'EGP', @payment_method, GETDATE(), 0, @order_id, @card_id);
    IF @payment_method = 'Wallet'
        UPDATE Customer
        SET wallet_balance = wallet_balance - @total
        WHERE customer_id = @customer_id;
    IF @voucher_id IS NOT NULL
        UPDATE Voucher
        SET status = 'Used'
        WHERE voucher_id = @voucher_id;
    UPDATE Cart
    SET status = 'Checked Out'
    WHERE cart_id = @cart_id;
    RETURN 0;
END
GO

-- BERRY
CREATE PROCEDURE Cancel_Order
@order_id INT
AS
BEGIN
    IF @order_id IS NULL
       OR NOT EXISTS (SELECT 1
                      FROM Orders
                      WHERE order_id = @order_id)
        RETURN -1;
    IF EXISTS (SELECT 1
               FROM Orders
               WHERE order_id = @order_id
                     AND status = 'Cancelled')
       OR EXISTS (SELECT 1
                  FROM SubOrder
                  WHERE order_id = @order_id
                        AND status IN ('Picked Up', 'Delivered'))
        RETURN -4;
    DECLARE @customer_id AS INT, @refund AS DECIMAL (10, 2), @method AS VARCHAR (20);
    SELECT @customer_id = c.customer_id
    FROM Orders AS o
         INNER JOIN
         Cart AS c
         ON o.cart_id = c.cart_id
    WHERE o.order_id = @order_id;
    SELECT @refund = amount - refunded_amount,
           @method = METHOD
    FROM Payment
    WHERE order_id = @order_id;
    UPDATE SubOrder
    SET status = 'Cancelled'
    WHERE order_id = @order_id
          AND status IN ('Placed', 'Assigned');
    UPDATE Orders
    SET status = 'Cancelled'
    WHERE order_id = @order_id;
    UPDATE v
    SET v.status = 'Unused'
    FROM Voucher AS v
         INNER JOIN
         Orders AS o
         ON v.voucher_id = o.voucher_id
    WHERE o.order_id = @order_id;
    UPDATE Orders
    SET voucher_id = NULL
    WHERE order_id = @order_id;
    IF @refund IS NOT NULL
       AND @refund > 0
        BEGIN
            UPDATE Payment
            SET refunded_amount = refunded_amount + @refund
            WHERE order_id = @order_id;
            IF @method <> 'Cash'
                UPDATE Customer
                SET wallet_balance = wallet_balance + @refund
                WHERE customer_id = @customer_id;
        END
    RETURN 0;
END
GO

-- BERRY
CREATE PROCEDURE Reorder
@order_id INT, @address_id INT
AS
BEGIN
    IF @order_id IS NULL
       OR @address_id IS NULL
        RETURN -1;
    DECLARE @customer_id AS INT, @old_cart_id AS INT;
    SELECT @customer_id = c.customer_id,
           @old_cart_id = c.cart_id
    FROM Orders AS o
         INNER JOIN
         Cart AS c
         ON o.cart_id = c.cart_id
    WHERE o.order_id = @order_id;
    IF @customer_id IS NULL
        RETURN -1;
    IF EXISTS (SELECT b.customer_id
               FROM Blacklist AS b
               WHERE b.customer_id = @customer_id)
        RETURN -3;
    IF NOT EXISTS (SELECT a.address_id
                   FROM Address AS a
                   WHERE a.customer_id = @customer_id
                         AND a.address_id = @address_id)
        RETURN -3;
    IF NOT EXISTS (SELECT o.zone_id
                   FROM Orders AS o
                        INNER JOIN
                        Address AS a
                        ON a.zone_id = o.zone_id
                   WHERE a.address_id = @address_id
                         AND o.order_id = @order_id)
        RETURN -5;
    IF EXISTS (SELECT cart_id
               FROM Cart
               WHERE address_id = @address_id
                     AND status = 'Active')
        RETURN -2;
    IF NOT EXISTS (SELECT ci.cart_id
                   FROM CartItem AS ci
                        INNER JOIN
                        Orders AS o
                        ON ci.cart_id = o.cart_id
                        INNER JOIN
                        Product AS p
                        ON ci.product_id = p.product_id
                        INNER JOIN
                        Business AS b
                        ON p.business_id = b.business_id
                   WHERE p.is_available = 1
                         AND b.status = 'Active'
                         AND ci.cart_id = @old_cart_id)
        RETURN -9;
    IF NOT EXISTS (SELECT a.address_id
                   FROM Address AS a
                   WHERE a.address_id = @address_id
                         AND a.is_active = 1)
        EXECUTE Change_Active_Address @customer_id, @address_id;
    EXECUTE Create_Cart @customer_id;
    DECLARE @cart_id AS INT;
    SELECT @cart_id = cart_id
    FROM Cart
    WHERE address_id = @address_id
          AND status = 'Active';
    INSERT INTO CartItem (cart_id, product_id, quantity, notes, unit_price)
    SELECT @cart_id,
           ci.product_id,
           ci.quantity,
           ci.notes,
           NULL
    FROM CartItem AS ci
         INNER JOIN
         Product AS p
         ON ci.product_id = p.product_id
         INNER JOIN
         Business AS b
         ON p.business_id = b.business_id
    WHERE ci.cart_id = @old_cart_id
          AND p.is_available = 1
          AND b.status = 'Active';
    RETURN 0;
END
GO

-- Gamila
CREATE PROCEDURE Submit_Feedback
@suborder_id INT, @headline VARCHAR (100), @description VARCHAR (500), @rating INT
AS
BEGIN
    IF @suborder_id IS NULL
       OR @headline IS NULL
       OR @headline = ''
       OR @rating IS NULL
       OR @rating < 1
       OR @rating > 5
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM suborder
                   WHERE suborder_id = @suborder_id)
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM suborder
                   WHERE suborder_id = @suborder_id
                         AND status = 'delivered')
        BEGIN
            RETURN -4;
        END
    IF EXISTS (SELECT *
               FROM feedback
               WHERE suborder_id = @suborder_id)
        BEGIN
            RETURN -2;
        END
    INSERT INTO feedback (headline, description, rating, feedback_date, suborder_id)
    VALUES              (@headline, @description, @rating, getdate(), @suborder_id);
    RETURN 0;
END
GO

-- Gamila
CREATE PROCEDURE Rate_Rider
@suborder_id INT, @rider_rating INT
AS
BEGIN
    IF @rider_rating IS NULL
       OR @rider_rating < 1
       OR @rider_rating > 5
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM suborder
                   WHERE suborder_id = @suborder_id)
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM suborder
                   WHERE suborder_id = @suborder_id
                         AND status = 'delivered')
        BEGIN
            RETURN -4;
        END
    IF NOT EXISTS (SELECT *
                   FROM delivery
                   WHERE suborder_id = @suborder_id)
        BEGIN
            RETURN -1;
        END
    IF EXISTS (SELECT *
               FROM delivery
               WHERE suborder_id = @suborder_id
                     AND rider_rating IS NOT NULL)
        BEGIN
            RETURN -2;
        END
    UPDATE delivery
    SET rider_rating = @rider_rating
    WHERE suborder_id = @suborder_id;
    RETURN 0;
END
GO

-- BERRY
CREATE FUNCTION My_Order_History
(@customer_id INT)
RETURNS TABLE 
AS
RETURN 
    (SELECT o.order_id,
            o.order_date,
            z.zone_name,
            o.status,
            (SELECT COUNT(*)
             FROM SubOrder AS s
             WHERE s.order_id = o.order_id) AS number_of_suborders,
            o.discount_amount,
            o.total_amount,
            p.method AS payment_method,
            p.refunded_amount
     FROM Orders AS o
          INNER JOIN
          Cart AS c
          ON o.cart_id = c.cart_id
          INNER JOIN
          ZONE AS z
          ON o.zone_id = z.zone_id
          LEFT OUTER JOIN
          Payment AS p
          ON p.order_id = o.order_id
     WHERE c.customer_id = @customer_id)
GO

-- Abdelmonem Walid Mohamed
CREATE PROCEDURE dbo.Toggle_Favorite
@customer_id INT, @item_id INT, @item_type VARCHAR (20)
AS
BEGIN
    IF @item_type IS NULL
       OR @item_type NOT IN ('Business', 'Product')
        RETURN -1;
    BEGIN TRY
        IF NOT EXISTS (SELECT *
                       FROM dbo.Customer
                       WHERE customer_id = @customer_id)
            BEGIN
                RETURN -3;
            END
        IF @item_type = 'Business'
            BEGIN
                IF NOT EXISTS (SELECT *
                               FROM dbo.Business
                               WHERE business_id = @item_id)
                    BEGIN
                        RETURN -1;
                    END
                IF EXISTS (SELECT *
                           FROM dbo.Favorite_Business
                           WHERE customer_id = @customer_id
                                 AND business_id = @item_id)
                    DELETE dbo.Favorite_Business
                    WHERE customer_id = @customer_id
                          AND business_id = @item_id;
                ELSE
                    INSERT INTO dbo.Favorite_Business (customer_id, business_id)
                    VALUES                           (@customer_id, @item_id);
            END
        ELSE
            BEGIN
                IF NOT EXISTS (SELECT *
                               FROM dbo.Product
                               WHERE product_id = @item_id)
                    BEGIN
                        RETURN -1;
                    END
                IF EXISTS (SELECT *
                           FROM dbo.Favorite_Product
                           WHERE customer_id = @customer_id
                                 AND product_id = @item_id)
                    DELETE dbo.Favorite_Product
                    WHERE customer_id = @customer_id
                          AND product_id = @item_id;
                ELSE
                    INSERT INTO dbo.Favorite_Product (customer_id, product_id)
                    VALUES                          (@customer_id, @item_id);
            END
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF ERROR_NUMBER() IN (2601, 2627)
            RETURN -2;
        RETURN -1;
    END CATCH
END
GO

-- Abdelmonem Walid Mohamed
CREATE FUNCTION dbo.My_Favorites
(@customer_id INT)
RETURNS TABLE 
AS
RETURN 
    (SELECT p.product_id,
            p.name AS product_name,
            b.name AS business_name,
            CAST (CASE WHEN b.status = 'Active'
                            AND p.is_available = 1 THEN 1 ELSE 0 END AS BIT) AS is_orderable
     FROM dbo.Favorite_Product AS f
          INNER JOIN
          dbo.Product AS p
          ON p.product_id = f.product_id
          INNER JOIN
          dbo.Business AS b
          ON b.business_id = p.business_id
     WHERE f.customer_id = @customer_id)
GO

-- Gamila
CREATE FUNCTION dbo.Recommended_Products
(@customer_id INT)
RETURNS TABLE 
AS
RETURN 
    (SELECT TOP 10 p.product_id,
                   p.name AS product_name,
                   b.name AS business_name,
                   p.category,
                   p.price - p.discount_amount AS final_price
     FROM product AS p
          INNER JOIN
          business AS b
          ON p.business_id = b.business_id
          INNER JOIN
          address AS a
          ON b.zone_id = a.zone_id
             AND a.customer_id = @customer_id
             AND a.is_active = 1
          INNER JOIN
          (SELECT p2.category,
                  sum(ci.quantity) AS units_ordered
           FROM orders AS o
                INNER JOIN
                cart AS c
                ON o.cart_id = c.cart_id
                INNER JOIN
                cartitem AS ci
                ON c.cart_id = ci.cart_id
                INNER JOIN
                product AS p2
                ON ci.product_id = p2.product_id
           WHERE c.customer_id = @customer_id
           GROUP BY p2.category) AS x
          ON p.category = x.category
     WHERE p.is_available = 1
           AND b.status = 'Active'
           AND NOT EXISTS (SELECT *
                           FROM orders AS o2
                                INNER JOIN
                                cart AS c2
                                ON o2.cart_id = c2.cart_id
                                INNER JOIN
                                cartitem AS ci2
                                ON c2.cart_id = ci2.cart_id
                           WHERE c2.customer_id = @customer_id
                                 AND ci2.product_id = p.product_id)
     ORDER BY x.units_ordered DESC, p.product_id ASC)
GO

-- Gamila
CREATE PROCEDURE Set_Rider_Availability
@rider_id INT, @is_available BIT
AS
BEGIN
    IF @rider_id IS NULL
       OR @is_available IS NULL
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM rider
                   WHERE rider_id = @rider_id)
        BEGIN
            RETURN -3;
        END
    UPDATE Rider
    SET is_available = @is_available
    WHERE rider_id = @rider_id;
    RETURN 0;
END
GO

-- Gamila
CREATE FUNCTION dbo.My_Active_Deliveries
(@rider_id INT)
RETURNS TABLE 
AS
RETURN 
    (SELECT d.delivery_id,
            o.order_id,
            s.suborder_id,
            b.name AS business_name,
            u.first_name + ' ' + u.last_name AS customer_name,
            a.description AS address_description,
            z.zone_name,
            s.status,
            d.assigned_at
     FROM delivery AS d
          INNER JOIN
          SubOrder AS s
          ON d.suborder_id = s.suborder_id
          INNER JOIN
          Orders AS o
          ON s.order_id = o.order_id
          INNER JOIN
          Business AS b
          ON s.business_id = b.business_id
          INNER JOIN
          Cart AS c
          ON o.cart_id = c.cart_id
          INNER JOIN
          Users AS u
          ON c.customer_id = u.user_id
          INNER JOIN
          Address AS a
          ON c.address_id = a.address_id
          INNER JOIN
          ZONE AS z
          ON o.zone_id = z.zone_id
     WHERE d.rider_id = @rider_id
           AND s.status IN ('Assigned', 'Picked Up'))
GO

-- Gamila
CREATE PROCEDURE Mark_Picked_Up
@delivery_id INT
AS
BEGIN
    IF @delivery_id IS NULL
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM delivery
                   WHERE delivery_id = @delivery_id)
        BEGIN
            RETURN -1;
        END
    IF NOT EXISTS (SELECT *
                   FROM delivery AS d
                        INNER JOIN
                        suborder AS s
                        ON d.suborder_id = s.suborder_id
                   WHERE d.delivery_id = @delivery_id
                         AND s.status = 'Assigned')
        BEGIN
            RETURN -4;
        END
    UPDATE delivery
    SET picked_up_at = getdate()
    WHERE delivery_id = @delivery_id;
    UPDATE orders
    SET status = 'in progress'
    WHERE order_id = (SELECT s.order_id
                      FROM suborder AS s
                           INNER JOIN
                           delivery AS d
                           ON s.suborder_id = d.suborder_id
                      WHERE d.delivery_id = @delivery_id);
    UPDATE suborder
    SET status = 'picked up'
    WHERE suborder_id = (SELECT suborder_id
                         FROM delivery
                         WHERE delivery_id = @delivery_id);
    RETURN 0;
END
GO

-- Gamila
CREATE PROCEDURE Mark_Delivered
@delivery_id INT
AS
BEGIN
    DECLARE @suborder_id AS INT;
    DECLARE @order_id AS INT;
    DECLARE @status AS VARCHAR (20);
    DECLARE @picked_up_at AS DATETIME;
    IF @delivery_id IS NULL
        BEGIN
            RETURN -1;
        END
    SELECT @suborder_id = s.suborder_id,
           @order_id = s.order_id,
           @status = s.status,
           @picked_up_at = d.picked_up_at
    FROM delivery AS d
         INNER JOIN
         suborder AS s
         ON d.suborder_id = s.suborder_id
    WHERE d.delivery_id = @delivery_id;
    IF @suborder_id IS NULL
        BEGIN
            RETURN -1;
        END
    IF @status IS NULL
       OR @status <> 'picked up'
       OR @picked_up_at IS NULL
        BEGIN
            RETURN -4;
        END
    UPDATE suborder
    SET status = 'delivered'
    WHERE suborder_id = @suborder_id;
    UPDATE delivery
    SET delivered_at = getdate(),
        tracking_time = datediff(MINUTE, @picked_up_at, getdate())
    WHERE delivery_id = @delivery_id;
    IF NOT EXISTS (SELECT *
                   FROM suborder
                   WHERE order_id = @order_id
                         AND status NOT IN ('delivered', 'cancelled'))
        BEGIN
            UPDATE orders
            SET status = 'delivered'
            WHERE order_id = @order_id;
        END
    ELSE
        BEGIN
            UPDATE orders
            SET status = 'in progress'
            WHERE order_id = @order_id;
        END
    RETURN 0;
END
GO

-- Gamila
CREATE FUNCTION dbo.My_Earnings
(@rider_id INT, @from_date DATE, @to_date DATE)
RETURNS TABLE 
AS
RETURN 
    (SELECT COUNT(s.suborder_id) AS completed_deliveries,
            CAST (isnull(sum(s.delivery_fee), 0) AS DECIMAL (10, 2)) AS total_delivery_fees,
            CAST (isnull(sum(s.delivery_fee), 0) * 0.80 AS DECIMAL (10, 2)) AS total_earnings
     FROM rider AS r
          LEFT OUTER JOIN
          delivery AS d
          ON r.rider_id = d.rider_id
             AND d.delivered_at >= @from_date
             AND d.delivered_at < dateadd(DAY, 1, @to_date)
          LEFT OUTER JOIN
          suborder AS s
          ON d.suborder_id = s.suborder_id
             AND s.status = 'delivered'
     WHERE r.rider_id = @rider_id
           AND @from_date <= @to_date
     GROUP BY r.rider_id)
GO

-- Gamila
CREATE FUNCTION dbo.My_Rating_Summary
(@rider_id INT)
RETURNS TABLE 
AS
RETURN 
    (SELECT avg(CAST (d1.rider_rating AS DECIMAL (10, 2))) AS avg_rating,
            COUNT(d1.rider_rating) AS ratings_count,
            (SELECT count(*)
             FROM delivery AS d
             WHERE d.rider_id = r.rider_id
                   AND d.rider_rating = 5) AS five_star,
            (SELECT count(*)
             FROM delivery AS d
             WHERE d.rider_id = r.rider_id
                   AND d.rider_rating = 4) AS four_star,
            (SELECT count(*)
             FROM delivery AS d
             WHERE d.rider_id = r.rider_id
                   AND d.rider_rating = 3) AS three_star,
            (SELECT count(*)
             FROM delivery AS d
             WHERE d.rider_id = r.rider_id
                   AND d.rider_rating = 2) AS two_star,
            (SELECT count(*)
             FROM delivery AS d
             WHERE d.rider_id = r.rider_id
                   AND d.rider_rating = 1) AS one_star
     FROM rider AS r
          LEFT OUTER JOIN
          delivery AS d1
          ON r.rider_id = d1.rider_id
     WHERE r.rider_id = @rider_id
     GROUP BY r.rider_id)
GO

-- Gamila
CREATE FUNCTION dbo.my_delivery_history
(@rider_id INT, @from_date DATE, @to_date DATE)
RETURNS TABLE 
AS
RETURN 
    (SELECT d.delivery_id,
            s.order_id,
            b.name AS business_name,
            s.status,
            d.assigned_at,
            d.picked_up_at,
            d.delivered_at,
            d.tracking_time
     FROM delivery AS d
          INNER JOIN
          suborder AS s
          ON d.suborder_id = s.suborder_id
          INNER JOIN
          business AS b
          ON s.business_id = b.business_id
     WHERE d.rider_id = @rider_id
           AND s.status IN ('delivered', 'cancelled')
           AND d.assigned_at >= @from_date
           AND d.assigned_at < dateadd(DAY, 1, @to_date)
           AND @from_date <= @to_date)
GO

-- Abdelmonem Walid Mohamed
CREATE FUNCTION dbo.Search_Platform
(@customer_id INT, @keyword VARCHAR (100))
RETURNS TABLE 
AS
RETURN 
    (SELECT b.business_id,
            b.name AS business_name,
            CASE WHEN b.name = @keyword THEN 1 WHEN b.name LIKE @keyword + '%' THEN 2 ELSE 3 END AS priority
     FROM dbo.Business AS b
          INNER JOIN
          dbo.Address AS a
          ON a.zone_id = b.zone_id
     WHERE a.customer_id = @customer_id
           AND a.is_active = 1
           AND b.status = 'Active'
           AND (@keyword IS NOT NULL
                AND @keyword <> '')
           AND b.name LIKE '%' + @keyword + '%')
GO

-- Gamila
CREATE FUNCTION dbo.Reconcile_Order_Totals
( )
RETURNS TABLE 
AS
RETURN 
    (SELECT o.order_id,
            isnull(x.sub_total, 0) - isnull(o.discount_amount, 0) AS expected_total,
            o.total_amount AS order_total,
            p.amount AS payment_amount
     FROM orders AS o
          LEFT OUTER JOIN
          (SELECT s.order_id,
                  sum(s.total_price + s.delivery_fee) AS sub_total
           FROM suborder AS s
           GROUP BY s.order_id) AS x
          ON o.order_id = x.order_id
          LEFT OUTER JOIN
          payment AS p
          ON o.order_id = p.order_id
     WHERE o.total_amount IS NULL
           OR p.payment_id IS NULL
           OR p.amount IS NULL
           OR o.total_amount <> isnull(x.sub_total, 0) - isnull(o.discount_amount, 0)
           OR p.amount <> o.total_amount)
GO

-- Abdelmonem Walid Mohamed
CREATE FUNCTION dbo.Nearby_Businesses_By_Category
(@address_id INT, @product_category VARCHAR (50))
RETURNS TABLE 
AS
RETURN 
    (SELECT b.business_id,
            b.name AS business_name,
            z.zone_name,
            CAST (CASE WHEN b.zone_id = a.zone_id THEN 1 ELSE 0 END AS BIT) AS same_zone,
            delivery_average.zone_avg_delivery_time
     FROM dbo.Business AS b
          INNER JOIN
          dbo.Zone AS z
          ON z.zone_id = b.zone_id
          INNER JOIN
          dbo.Address AS a
          ON a.address_id = @address_id
          LEFT OUTER JOIN
          (SELECT delivered_business.zone_id,
                  CAST (AVG(CAST (d.tracking_time AS DECIMAL (10, 2))) AS DECIMAL (10, 2)) AS zone_avg_delivery_time
           FROM dbo.Delivery AS d
                INNER JOIN
                dbo.SubOrder AS so
                ON so.suborder_id = d.suborder_id
                INNER JOIN
                dbo.Business AS delivered_business
                ON delivered_business.business_id = so.business_id
           WHERE so.status = 'Delivered'
           GROUP BY delivered_business.zone_id) AS delivery_average
          ON delivery_average.zone_id = b.zone_id
     WHERE b.status = 'Active'
           AND @product_category IS NOT NULL
           AND @product_category <> ''
           AND b.business_id IN (SELECT p.business_id
                                 FROM dbo.Product AS p
                                 WHERE p.category = @product_category
                                       AND p.is_available = 1))
GO

-- Gamila
CREATE FUNCTION dbo.Platform_Health_Snapshot
( )
RETURNS TABLE 
AS
RETURN 
    (SELECT (SELECT count(*)
             FROM business
             WHERE status = 'active') AS active_businesses,
            (SELECT count(*)
             FROM rider
             WHERE is_available = 1) AS available_riders,
            (SELECT count(*)
             FROM orders
             WHERE CAST (order_date AS DATE) = CAST (getdate() AS DATE)) AS orders_today,
            (SELECT avg(CAST (tracking_time AS DECIMAL (10, 2)))
             FROM delivery
             WHERE delivered_at >= CAST (getdate() AS DATE)
                   AND delivered_at < dateadd(DAY, 1, CAST (getdate() AS DATE))) AS avg_delivery_time_today,
            (SELECT count(*)
             FROM feedback
             WHERE rating <= 2
                   AND feedback_date >= CAST (getdate() AS DATE)
                   AND feedback_date < dateadd(DAY, 1, CAST (getdate() AS DATE))) AS low_ratings_today)
GO
--