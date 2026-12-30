USE NhaHangDB;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.BanAn', 'BatDauPhucVuLuc') IS NULL
    ALTER TABLE dbo.BanAn ADD BatDauPhucVuLuc DATETIME2 NULL;

IF COL_LENGTH('dbo.DonDatBan', 'BatDauPhucVuLuc') IS NULL
    ALTER TABLE dbo.DonDatBan ADD BatDauPhucVuLuc DATETIME2 NULL;
IF COL_LENGTH('dbo.DonDatBan', 'VietQrDemo') IS NULL
    ALTER TABLE dbo.DonDatBan ADD VietQrDemo BIT NULL;
IF COL_LENGTH('dbo.DonDatBan', 'VietQrMaNganHang') IS NULL
    ALTER TABLE dbo.DonDatBan ADD VietQrMaNganHang NVARCHAR(MAX) NULL;
IF COL_LENGTH('dbo.DonDatBan', 'VietQrTenNganHang') IS NULL
    ALTER TABLE dbo.DonDatBan ADD VietQrTenNganHang NVARCHAR(MAX) NULL;
IF COL_LENGTH('dbo.DonDatBan', 'VietQrSoTaiKhoan') IS NULL
    ALTER TABLE dbo.DonDatBan ADD VietQrSoTaiKhoan NVARCHAR(MAX) NULL;
IF COL_LENGTH('dbo.DonDatBan', 'VietQrTenChuTaiKhoan') IS NULL
    ALTER TABLE dbo.DonDatBan ADD VietQrTenChuTaiKhoan NVARCHAR(MAX) NULL;

IF OBJECT_ID('dbo.YeuCauDatBan', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.YeuCauDatBan (
        NguoiGuiId INT              NOT NULL,
        Khoa       UNIQUEIDENTIFIER NOT NULL,
        DonDatBanId INT             NULL REFERENCES dbo.DonDatBan(Id),
        DaHuy      BIT              NOT NULL,
        CONSTRAINT PK_YeuCauDatBan PRIMARY KEY (NguoiGuiId, Khoa)
    );
END;

COMMIT TRANSACTION;
GO

-- Các đơn thiếu thông tin nhận tiền cần được đối soát theo từng đơn trong giao diện quản trị.
