-- ============================================
-- Migration: Add UserModuleAccess and CashCounterDenomination tables
-- Run this on your SQL Server production database
-- ============================================

-- Create UserModuleAccesses table
IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='UserModuleAccesses' AND xtype='U')
BEGIN
    CREATE TABLE UserModuleAccesses (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL,
        ModuleName NVARCHAR(100) NOT NULL,
        CanView BIT NOT NULL DEFAULT 1,
        CanCreate BIT NOT NULL DEFAULT 1,
        CanEdit BIT NOT NULL DEFAULT 1,
        CanDelete BIT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_UserModuleAccesses_Users_UserId FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_UserModuleAccesses_UserId ON UserModuleAccesses(UserId);
    CREATE INDEX IX_UserModuleAccesses_UserId_ModuleName ON UserModuleAccesses(UserId, ModuleName);
END
GO

-- Create CashCounterDenominations table
IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='CashCounterDenominations' AND xtype='U')
BEGIN
    CREATE TABLE CashCounterDenominations (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL,
        DenominationDate DATETIME2 NOT NULL,
        DenominationName NVARCHAR(50) NOT NULL,
        Quantity INT NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        Notes NVARCHAR(200) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_CashCounterDenominations_Users_UserId FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_CashCounterDenominations_UserId ON CashCounterDenominations(UserId);
    CREATE INDEX IX_CashCounterDenominations_Date ON CashCounterDenominations(DenominationDate);
    CREATE INDEX IX_CashCounterDenominations_UserId_Date ON CashCounterDenominations(UserId, DenominationDate);
END
GO

PRINT 'Migration completed successfully!';
