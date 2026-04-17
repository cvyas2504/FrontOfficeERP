using Microsoft.AspNetCore.Server.IISIntegration;
using FrontOfficeERP.Data;
using FrontOfficeERP.Hubs;
using FrontOfficeERP.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });

// ============================================================
// HARDCODED CONNECTION STRING — bypasses all config overrides
// runasp.net sometimes injects a broken connection string that
// overrides appsettings.json. This ensures we always use the
// correct connection string.
// ============================================================
var connString = "Server=tcp:db47675.public.databaseasp.net,1433;Database=db47675;User Id=db47675;Password=T!t6+9DdZs7_;Encrypt=True;TrustServerCertificate=True;Connect Timeout=30;";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
    }));

// Authentication & Authorization
builder.Services.AddAuthentication(IISDefaults.AuthenticationScheme);

// HttpContextAccessor for session/auth services
builder.Services.AddHttpContextAccessor();

// Session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// SignalR for Live Chat
builder.Services.AddSignalR();

// Register custom services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<DutyRosterService>();
builder.Services.AddScoped<ChatService>();

var app = builder.Build();

// ============================================================
// DIAGNOSTIC HEALTH CHECK ENDPOINT
// Visit /health in browser to test DB connection
// ============================================================
app.MapGet("/health", async (ApplicationDbContext db) =>
{
    try
    {
        var userCount = await db.Users.CountAsync();
        var reportCount = await db.CashReports.CountAsync();
        return Results.Ok(new {
            status = "OK",
            message = "Database connected successfully",
            connectionTest = $"Found {userCount} users, {reportCount} cash reports",
            connectionString = connString.Substring(0, 60) + "..."
        });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Database connection failed: {ex.Message}");
    }
});

// Auto-create / migrate tables on startup — OPTIMIZED single connection
using (var scope = app.Services.CreateScope())
{
    try
    {
        using var conn = new SqlConnection(connString);
        conn.Open();
        Console.WriteLine("[Migration] Database connected successfully.");

        // Cache all table and column names in memory (single query each)
        var tableSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = new SqlCommand(
            "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA='dbo'", conn))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read()) tableSet.Add(reader.GetString(0));
        }

        var columnSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = new SqlCommand(
            "SELECT TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='dbo'", conn))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read()) columnSet.Add($"{reader.GetString(0)}.{reader.GetString(1)}");
        }

        bool TableExists(string t) => tableSet.Contains(t);
        bool ColumnExists(string t, string c) => columnSet.Contains($"{t}.{c}");

        void RunSql(string sql, string label)
        {
            try
            {
                using var cmd = new SqlCommand(sql, conn);
                cmd.CommandTimeout = 60;
                cmd.ExecuteNonQuery();
                Console.WriteLine($"[Migration OK] {label}");
            }
            catch (Exception ex) { Console.WriteLine($"[Migration WARN] {label}: {ex.Message}"); }
        }

        // 1. IsAdmin column
        if (!ColumnExists("Users", "IsAdmin"))
        {
            RunSql("ALTER TABLE [dbo].[Users] ADD [IsAdmin] BIT NOT NULL DEFAULT 0", "Add IsAdmin column");
            RunSql("UPDATE [dbo].[Users] SET [IsAdmin] = 1 WHERE [Id] = 1", "Set admin IsAdmin=1");
        }
        else
            RunSql("UPDATE [dbo].[Users] SET [IsAdmin] = 1 WHERE [Id] = 1 AND [IsAdmin] = 0", "Ensure admin IsAdmin=1");

        // 2. Remove RoleId if exists
        if (ColumnExists("Users", "RoleId"))
        {
            RunSql(@"DECLARE @sql NVARCHAR(MAX)='';SELECT @sql+='ALTER TABLE [dbo].[Users] DROP CONSTRAINT '+dc.name+';' FROM sys.default_constraints dc JOIN sys.columns c ON dc.parent_column_id=c.column_id AND dc.parent_object_id=c.object_id WHERE c.object_id=OBJECT_ID('[dbo].[Users]') AND c.name='RoleId';EXEC sp_executesql @sql;", "Drop RoleId constraints");
            RunSql(@"DECLARE @sql NVARCHAR(MAX)='';SELECT @sql+='ALTER TABLE [dbo].[Users] DROP CONSTRAINT '+fk.name+';' FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fk.object_id=fkc.constraint_object_id JOIN sys.columns c ON fkc.parent_object_id=c.object_id AND fkc.parent_column_id=c.column_id WHERE c.object_id=OBJECT_ID('[dbo].[Users]') AND c.name='RoleId';EXEC sp_executesql @sql;", "Drop RoleId FK");
            RunSql(@"DECLARE @sql NVARCHAR(MAX)='';SELECT @sql+='DROP INDEX ['+i.name+'] ON [dbo].[Users];' FROM sys.indexes i JOIN sys.index_columns ic ON i.object_id=ic.object_id AND i.index_id=ic.index_id JOIN sys.columns c ON ic.object_id=c.object_id AND ic.column_id=c.column_id WHERE c.object_id=OBJECT_ID('[dbo].[Users]') AND c.name='RoleId' AND i.name IS NOT NULL;EXEC sp_executesql @sql;", "Drop RoleId indexes");
            RunSql("ALTER TABLE [dbo].[Users] DROP COLUMN [RoleId]", "Drop RoleId column");
        }

        // 3. CanPrint column
        if (TableExists("UserModuleAccesses") && !ColumnExists("UserModuleAccesses", "CanPrint"))
            RunSql("ALTER TABLE [dbo].[UserModuleAccesses] ADD [CanPrint] BIT NOT NULL DEFAULT 0", "Add CanPrint");

        // 4. UserModuleAccesses table
        if (!TableExists("UserModuleAccesses"))
        { RunSql("CREATE TABLE [dbo].[UserModuleAccesses](Id INT IDENTITY(1,1) PRIMARY KEY,UserId INT NOT NULL,ModuleName NVARCHAR(100) NOT NULL,CanView BIT NOT NULL DEFAULT 0,CanCreate BIT NOT NULL DEFAULT 0,CanEdit BIT NOT NULL DEFAULT 0,CanDelete BIT NOT NULL DEFAULT 0,CanPrint BIT NOT NULL DEFAULT 0,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),CONSTRAINT FK_UserMA_Users FOREIGN KEY(UserId) REFERENCES [dbo].[Users](Id) ON DELETE CASCADE,CONSTRAINT UQ_UserMA_UserModule UNIQUE(UserId,ModuleName));", "Create UserModuleAccesses"); }

        // 5. CashCenterEntries
        if (!TableExists("CashCenterEntries"))
        { RunSql("CREATE TABLE [dbo].[CashCenterEntries](Id INT IDENTITY(1,1) PRIMARY KEY,EntryDate DATE NOT NULL,CreatedBy INT NULL,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),UpdatedBy INT NULL,UpdatedAt DATETIME2 NULL,Remarks NVARCHAR(500) NULL,CONSTRAINT UQ_CashCenterEntries_Date UNIQUE(EntryDate));", "Create CashCenterEntries"); }

        // 6. CashCenterUserEntries
        if (!TableExists("CashCenterUserEntries"))
        { RunSql("CREATE TABLE [dbo].[CashCenterUserEntries](Id INT IDENTITY(1,1) PRIMARY KEY,CashCenterEntryId INT NOT NULL,StaffName NVARCHAR(100) NOT NULL,OpdReceipts DECIMAL(18,2) NOT NULL DEFAULT 0,OpdCash DECIMAL(18,2) NOT NULL DEFAULT 0,OpdDiscount DECIMAL(18,2) NOT NULL DEFAULT 0,OpdRefund DECIMAL(18,2) NOT NULL DEFAULT 0,IpdReceipts DECIMAL(18,2) NOT NULL DEFAULT 0,IpdCash DECIMAL(18,2) NOT NULL DEFAULT 0,IpdDiscount DECIMAL(18,2) NOT NULL DEFAULT 0,IpdRefund DECIMAL(18,2) NOT NULL DEFAULT 0,Cash DECIMAL(18,2) NOT NULL DEFAULT 0,ChequeDD DECIMAL(18,2) NOT NULL DEFAULT 0,CardDC DECIMAL(18,2) NOT NULL DEFAULT 0,Paytm DECIMAL(18,2) NOT NULL DEFAULT 0,TransferAC DECIMAL(18,2) NOT NULL DEFAULT 0,TransferHO DECIMAL(18,2) NOT NULL DEFAULT 0,Total DECIMAL(18,2) NOT NULL DEFAULT 0,Denom2000 INT NOT NULL DEFAULT 0,Denom500 INT NOT NULL DEFAULT 0,Denom200 INT NOT NULL DEFAULT 0,Denom100 INT NOT NULL DEFAULT 0,Denom50 INT NOT NULL DEFAULT 0,Denom20 INT NOT NULL DEFAULT 0,Denom10 INT NOT NULL DEFAULT 0,Denom5 INT NOT NULL DEFAULT 0,Denom1 INT NOT NULL DEFAULT 0,DenominationTotal DECIMAL(18,2) NOT NULL DEFAULT 0,CONSTRAINT FK_CCU_CashCenter FOREIGN KEY(CashCenterEntryId) REFERENCES [dbo].[CashCenterEntries](Id) ON DELETE CASCADE);", "Create CashCenterUserEntries"); }

        // 7. CashReports
        if (!TableExists("CashReports"))
        { RunSql("CREATE TABLE [dbo].[CashReports](Id INT IDENTITY(1,1) PRIMARY KEY,ReportDate DATE NOT NULL,CreatedBy INT NULL,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),OpCash DECIMAL(18,2) NOT NULL DEFAULT 0,OpDiscount DECIMAL(18,2) NOT NULL DEFAULT 0,OpRefund DECIMAL(18,2) NOT NULL DEFAULT 0,OpOutstand DECIMAL(18,2) NOT NULL DEFAULT 0,OpOutstandDis DECIMAL(18,2) NOT NULL DEFAULT 0,OpOutstandRec DECIMAL(18,2) NOT NULL DEFAULT 0,IpCash DECIMAL(18,2) NOT NULL DEFAULT 0,IpDiscount DECIMAL(18,2) NOT NULL DEFAULT 0,IpRefund DECIMAL(18,2) NOT NULL DEFAULT 0,IpOutstand DECIMAL(18,2) NOT NULL DEFAULT 0,IpOutstandDis DECIMAL(18,2) NOT NULL DEFAULT 0,IpOutstandRec DECIMAL(18,2) NOT NULL DEFAULT 0,TpaAmount DECIMAL(18,2) NOT NULL DEFAULT 0,ByCardPaytm DECIMAL(18,2) NOT NULL DEFAULT 0,NeftImpsRtgs DECIMAL(18,2) NOT NULL DEFAULT 0,Cheque DECIMAL(18,2) NOT NULL DEFAULT 0,ImpsRefund DECIMAL(18,2) NOT NULL DEFAULT 0,TransferToAccount DECIMAL(18,2) NOT NULL DEFAULT 0,TransferToHO DECIMAL(18,2) NOT NULL DEFAULT 0,ShortAmount DECIMAL(18,2) NOT NULL DEFAULT 0,ShortAmountUser NVARCHAR(100) NULL,AdvanceAmount1 DECIMAL(18,2) NOT NULL DEFAULT 0,AdvanceDate1 DATE NULL,AdvanceAmount2 DECIMAL(18,2) NOT NULL DEFAULT 0,AdvanceDate2 DATE NULL,ImpsAmount DECIMAL(18,2) NOT NULL DEFAULT 0,OpPaytm DECIMAL(18,2) NOT NULL DEFAULT 0,IpPaytm DECIMAL(18,2) NOT NULL DEFAULT 0,CONSTRAINT UQ_CashReports_Date UNIQUE(ReportDate));", "Create CashReports"); }

        // 8. CashReportTransactions
        if (!TableExists("CashReportTransactions"))
        { RunSql("CREATE TABLE [dbo].[CashReportTransactions](Id INT IDENTITY(1,1) PRIMARY KEY,CashReportId INT NOT NULL,RowOrder INT NOT NULL DEFAULT 0,Opd DECIMAL(18,2) NOT NULL DEFAULT 0,Ip DECIMAL(18,2) NOT NULL DEFAULT 0,DueIp DECIMAL(18,2) NOT NULL DEFAULT 0,DueOp DECIMAL(18,2) NOT NULL DEFAULT 0,DisOp DECIMAL(18,2) NOT NULL DEFAULT 0,DisIp DECIMAL(18,2) NOT NULL DEFAULT 0,Cancel DECIMAL(18,2) NOT NULL DEFAULT 0,Refund DECIMAL(18,2) NOT NULL DEFAULT 0,Card DECIMAL(18,2) NOT NULL DEFAULT 0,Cheque DECIMAL(18,2) NOT NULL DEFAULT 0,Paytm DECIMAL(18,2) NOT NULL DEFAULT 0,TransferAccount DECIMAL(18,2) NOT NULL DEFAULT 0,TransferHO DECIMAL(18,2) NOT NULL DEFAULT 0,Cash DECIMAL(18,2) NOT NULL DEFAULT 0,CONSTRAINT FK_CRT_CashReport FOREIGN KEY(CashReportId) REFERENCES [dbo].[CashReports](Id) ON DELETE CASCADE);", "Create CashReportTransactions"); }

        // 9. CashReportCounters
        if (!TableExists("CashReportCounters"))
        { RunSql("CREATE TABLE [dbo].[CashReportCounters](Id INT IDENTITY(1,1) PRIMARY KEY,CashReportId INT NOT NULL,StaffName NVARCHAR(100) NOT NULL,Denom2000 INT NOT NULL DEFAULT 0,Denom500 INT NOT NULL DEFAULT 0,Denom200 INT NOT NULL DEFAULT 0,Denom100 INT NOT NULL DEFAULT 0,Denom50 INT NOT NULL DEFAULT 0,Denom20 INT NOT NULL DEFAULT 0,Denom10 INT NOT NULL DEFAULT 0,Denom5 INT NOT NULL DEFAULT 0,Denom1 INT NOT NULL DEFAULT 0,Total DECIMAL(18,2) NOT NULL DEFAULT 0,CreatedBy NVARCHAR(100) NULL,CONSTRAINT FK_CRC_CashReport FOREIGN KEY(CashReportId) REFERENCES [dbo].[CashReports](Id) ON DELETE CASCADE);", "Create CashReportCounters"); }

        // 10. CashReportCompanyOutstandings
        if (!TableExists("CashReportCompanyOutstandings"))
        { RunSql("CREATE TABLE [dbo].[CashReportCompanyOutstandings](Id INT IDENTITY(1,1) PRIMARY KEY,CashReportId INT NOT NULL,CompanyName NVARCHAR(200) NOT NULL,OpOsOpd DECIMAL(18,2) NOT NULL DEFAULT 0,IpOsIpd DECIMAL(18,2) NOT NULL DEFAULT 0,IpOsDis DECIMAL(18,2) NOT NULL DEFAULT 0,IpOsRec DECIMAL(18,2) NOT NULL DEFAULT 0,OpOsRec DECIMAL(18,2) NOT NULL DEFAULT 0,CONSTRAINT FK_CRCop_CashReport FOREIGN KEY(CashReportId) REFERENCES [dbo].[CashReports](Id) ON DELETE CASCADE);", "Create CashReportCompanyOutstandings"); }

        // 11. CashReportStaffCollections
        if (!TableExists("CashReportStaffCollections"))
        { RunSql("CREATE TABLE [dbo].[CashReportStaffCollections](Id INT IDENTITY(1,1) PRIMARY KEY,CashReportId INT NOT NULL,StaffName NVARCHAR(100) NOT NULL,CollectedFrom NVARCHAR(100) NOT NULL,Amount DECIMAL(18,2) NOT NULL DEFAULT 0,CONSTRAINT FK_CRSc_CashReport FOREIGN KEY(CashReportId) REFERENCES [dbo].[CashReports](Id) ON DELETE CASCADE);", "Create CashReportStaffCollections"); }

        // 12. ChatMessages
        if (!TableExists("ChatMessages"))
        { RunSql("CREATE TABLE [dbo].[ChatMessages](Id INT IDENTITY(1,1) PRIMARY KEY,SenderId INT NOT NULL,ReceiverId INT NULL,Message NVARCHAR(1000) NOT NULL DEFAULT '',MessageType NVARCHAR(50) NOT NULL DEFAULT 'Text',FilePath NVARCHAR(500) NULL,FileName NVARCHAR(200) NULL,IsRead BIT NOT NULL DEFAULT 0,SentAt DATETIME2 NOT NULL DEFAULT GETDATE(),CONSTRAINT FK_CM_Sender FOREIGN KEY(SenderId) REFERENCES [dbo].[Users](Id) ON DELETE NO ACTION,CONSTRAINT FK_CM_Receiver FOREIGN KEY(ReceiverId) REFERENCES [dbo].[Users](Id) ON DELETE SET NULL);CREATE INDEX IX_ChatMessages_SentAt ON [dbo].[ChatMessages](SentAt);CREATE INDEX IX_ChatMessages_SenderId ON [dbo].[ChatMessages](SenderId);CREATE INDEX IX_ChatMessages_ReceiverId ON [dbo].[ChatMessages](ReceiverId);", "Create ChatMessages"); }

        // 13. Fix ChatMessages FK
        if (TableExists("ChatMessages"))
        { RunSql("IF EXISTS(SELECT * FROM sys.foreign_keys WHERE name='FK_CM_Sender' AND parent_object_id=OBJECT_ID('ChatMessages')) BEGIN ALTER TABLE [dbo].[ChatMessages] DROP CONSTRAINT FK_CM_Sender;ALTER TABLE [dbo].[ChatMessages] ADD CONSTRAINT FK_CM_Sender FOREIGN KEY(SenderId) REFERENCES [dbo].[Users](Id) ON DELETE NO ACTION;END", "Fix ChatMessages FK"); }

        // 14. LiveNotifications
        if (!TableExists("LiveNotifications"))
        { RunSql("CREATE TABLE [dbo].[LiveNotifications](Id INT IDENTITY(1,1) PRIMARY KEY,Message NVARCHAR(1000) NOT NULL,Priority NVARCHAR(50) NULL,IsActive BIT NOT NULL DEFAULT 1,PostedBy NVARCHAR(100) NULL,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),ExpiresAt DATETIME2 NULL);CREATE INDEX IX_LiveNotifications_CreatedAt ON [dbo].[LiveNotifications](CreatedAt);CREATE INDEX IX_LiveNotifications_IsActive ON [dbo].[LiveNotifications](IsActive);", "Create LiveNotifications"); }

        // 15. Cleanup expired notifications
        RunSql("UPDATE [dbo].[LiveNotifications] SET [IsActive]=0 WHERE [ExpiresAt] IS NOT NULL AND [ExpiresAt]<GETDATE()", "Cleanup notifications");

        // 16. CompanyMasters
        if (!TableExists("CompanyMasters"))
        { RunSql("CREATE TABLE [dbo].[CompanyMasters](Id INT IDENTITY(1,1) PRIMARY KEY,CompanyName NVARCHAR(200) NOT NULL,ContactPerson NVARCHAR(200) NULL,PhoneNumber NVARCHAR(50) NULL,Email NVARCHAR(200) NULL,Address NVARCHAR(500) NULL,IsActive BIT NOT NULL DEFAULT 1,CreatedBy NVARCHAR(100) NULL,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),UpdatedAt DATETIME2 NULL,CONSTRAINT UQ_CompanyMasters_Name UNIQUE(CompanyName));", "Create CompanyMasters"); }

        // 17. Add calculated columns to CashReports (all at once if missing)
        if (TableExists("CashReports"))
        {
            var newCols = new[] {
                ("NetOpdCash","[NetOpdCash] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("NetIpdCash","[NetIpdCash] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("TotalCash","[TotalCash] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("NetAmount","[NetAmount] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("NetCashAmount","[NetCashAmount] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("BalanceAmount","[BalanceAmount] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("SectionBCard","[SectionBCard] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("SectionBCheque","[SectionBCheque] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("SectionBPaytm","[SectionBPaytm] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("SectionBTransferAccount","[SectionBTransferAccount] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("SectionBTransferHO","[SectionBTransferHO] DECIMAL(18,2) NOT NULL DEFAULT 0"),
                ("SectionBCash","[SectionBCash] DECIMAL(18,2) NOT NULL DEFAULT 0"),
            };
            foreach (var (col, sql) in newCols)
            {
                if (!ColumnExists("CashReports", col))
                    RunSql($"ALTER TABLE [dbo].[CashReports] ADD {sql}", $"Add {col}");
            }
        }

        Console.WriteLine("[Migration] All migrations completed successfully.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Migration ERROR] {ex.Message}");
        // Don't crash the app — it will still start
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.MapHub<ChatHub>("/chathub");

app.Run();
