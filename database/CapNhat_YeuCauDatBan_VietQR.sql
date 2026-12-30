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

-- Phân loại lại các đơn cũ chưa có cờ VietQrDemo (NULL) để tránh đơn demo cũ lẫn vào giữ bàn hoặc doanh thu thật.
-- Lưu ý: Dùng batch riêng sau COMMIT để SQL Server nhận diện cột mới thêm ở batch trên.
-- Nếu hệ thống trước đó có đơn cọc thật đã đối soát thủ công, quản trị viên có thể cập nhật lại VietQrDemo = 0 cho mã đơn cụ thể.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

UPDATE dbo.DonDatBan
SET VietQrDemo = 0
WHERE VietQrDemo IS NULL AND TienCoc <= 0;

UPDATE dbo.DonDatBan
SET VietQrDemo = 1
WHERE VietQrDemo IS NULL AND TienCoc > 0 AND VietQrSoTaiKhoan IS NULL;

COMMIT TRANSACTION;
GO
