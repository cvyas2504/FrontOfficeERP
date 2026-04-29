using FrontOfficeERP.Filters;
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
// Connection String — loaded from appsettings.json or environment variable
// Fallback only used if both are missing (for local development)
// ============================================================
var connString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
    ?? "Server=localhost;Database=FrontOfficeERP;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
    }));

// Authentication & Authorization
builder.Services.AddAuthentication(IISDefaults.AuthenticationScheme);

// HttpContextAccessor for session/auth services
builder.Services.AddHttpContextAccessor();

// Session with sliding expiration
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// SignalR for Live Chat
builder.Services.AddSignalR();

// Register custom services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<DutyRosterService>();
builder.Services.AddScoped<ChatService>();
builder.Services.AddScoped<ActivityLoggingService>();
builder.Services.AddTransient<WordDocumentService>();
builder.Services.AddScoped<UserActivityService>();
builder.Services.AddScoped<LiveScreenService>();
builder.Services.AddScoped<TaskNotificationService>();
builder.Services.AddTransient<ThesisFormatterService>();  
// Register activity logging filter globally
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ActivityLogActionFilter>();
});
var app = builder.Build();

// ============================================================
// DIAGNOSTIC HEALTH CHECK ENDPOINT
// Visit /health in browser to test DB connection
// NOTE: No connection string info is exposed
// ============================================================
// ============================================================
// DIAGNOSTIC ENDPOINT — visit /diag to see actual error details
// ============================================================
app.MapGet("/diag", (IConfiguration config) =>
{
    var connStr = config.GetConnectionString("DefaultConnection")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
        ?? "(none)";
    // Show sanitized connection info (hide password if present)
    var sanitized = connStr;
    if (sanitized.Contains("Password=", StringComparison.OrdinalIgnoreCase))
    {
        var parts = sanitized.Split(';');
        sanitized = string.Join(";", parts.Where(p =>
            !p.StartsWith("Password=", StringComparison.OrdinalIgnoreCase)));
        sanitized += ";Password=***";
    }
    return Results.Ok(new {
        db = "connection_test",
        connectionString = sanitized,
        sqlServerTest = TestSqlServerConnection(connStr),
        hint = "If sqlServerTest shows ERROR, SQL Server is not installed or not reachable. Install SQL Server Express or update the connection string in appsettings.json"
    });
});

app.MapGet("/diag/tables", async (ApplicationDbContext db) =>
{
    var results = new List<object>();
    try { var c = await db.Users.CountAsync(); results.Add(new { table = "Users", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "Users", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.Employees.CountAsync(); results.Add(new { table = "Employees", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "Employees", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.TaskMasters.CountAsync(); results.Add(new { table = "TaskMasters", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "TaskMasters", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.TaskAssignments.CountAsync(); results.Add(new { table = "TaskAssignments", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "TaskAssignments", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.ChatMessages.CountAsync(); results.Add(new { table = "ChatMessages", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "ChatMessages", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.CashReports.CountAsync(); results.Add(new { table = "CashReports", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "CashReports", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.DutyShifts.CountAsync(); results.Add(new { table = "DutyShifts", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "DutyShifts", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.CompanyMasters.CountAsync(); results.Add(new { table = "CompanyMasters", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "CompanyMasters", status = "ERROR", error = ex.GetBaseException().Message }); }
    try { var c = await db.UserModuleAccesses.CountAsync(); results.Add(new { table = "UserModuleAccesses", status = "OK", count = c }); }
    catch (Exception ex) { results.Add(new { table = "UserModuleAccesses", status = "ERROR", error = ex.GetBaseException().Message }); }
    return Results.Ok(new { db = "connected", tables = results });
});

app.MapGet("/diag/createdb", (IConfiguration config) =>
{
    var connStr = config.GetConnectionString("DefaultConnection")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
        ?? "";
    try
    {
        // Extract server name from connection string and connect to master to create DB
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connStr);
        var initialCatalog = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        using var conn = new Microsoft.Data.SqlClient.SqlConnection(builder.ConnectionString);
        conn.Open();

        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(
            $"IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'{initialCatalog}') " +
            $"CREATE DATABASE [{initialCatalog}]", conn);
        cmd.CommandTimeout = 60;
        cmd.ExecuteNonQuery();

        return Results.Ok(new { status = "OK", message = $"Database '{initialCatalog}' created successfully!" });
    }
    catch (Exception ex)
    {
        return Results.Ok(new { status = "ERROR", message = $"Failed to create database: {ex.GetBaseException().Message}", hint = "Make sure SQL Server is installed and running. For LocalDB, use: Server=(localdb)\\mssqllocaldb" });
    }
});

static object TestSqlServerConnection(string connStr)
{
    try
    {
        using var conn = new Microsoft.Data.SqlClient.SqlConnection(connStr);
        conn.Open();
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT @@VERSION", conn);
        var version = cmd.ExecuteScalar()?.ToString() ?? "";
        return new { status = "OK", sqlVersion = version.Substring(0, Math.Min(80, version.Length)) };
    }
    catch (Exception ex)
    {
        return new { status = "ERROR", error = ex.GetBaseException().Message };
    }
}

app.MapGet("/health", async (ApplicationDbContext db) =>
{
    try
    {
        var userCount = await db.Users.CountAsync();
        var reportCount = await db.CashReports.CountAsync();
        return Results.Ok(new {
            status = "OK",
            message = "Database connected successfully",
            connectionTest = $"Found {userCount} users, {reportCount} cash reports"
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
        { RunSql("CREATE TABLE [dbo].[CompanyMasters](Id INT IDENTITY(1,1) PRIMARY KEY,CompanyName NVARCHAR(200) NOT NULL,ContactPerson NVARCHAR(200) NULL,PhoneNumber NVARCHAR(50) NULL,Email NVARCHAR(200) NULL,Address NVARCHAR(500) NULL,IsActive BIT NOT NULL DEFAULT 1,CreatedBy NVARCHAR(100) NULL,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),UpdatedAt DATETIME2 NULL,SortOrder INT NOT NULL DEFAULT 0,CONSTRAINT UQ_CompanyMasters_Name UNIQUE(CompanyName));", "Create CompanyMasters"); }

        // 16b. Add SortOrder column if missing (table existed before SortOrder was added)
        if (TableExists("CompanyMasters") && !ColumnExists("CompanyMasters", "SortOrder"))
        { RunSql("ALTER TABLE [dbo].[CompanyMasters] ADD [SortOrder] INT NOT NULL DEFAULT 0", "Add SortOrder to CompanyMasters"); }

        // 17. TaskMasters table
        if (!TableExists("TaskMasters"))
        { RunSql("CREATE TABLE [dbo].[TaskMasters](Id INT IDENTITY(1,1) PRIMARY KEY,TaskName NVARCHAR(200) NOT NULL,Description NVARCHAR(2000) NOT NULL DEFAULT '',Category NVARCHAR(100) NULL,Priority INT NOT NULL DEFAULT 1,IsActive BIT NOT NULL DEFAULT 1,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE());CREATE INDEX IX_TaskMasters_IsActive ON [dbo].[TaskMasters](IsActive);", "Create TaskMasters"); }

        // 18. TaskAssignments table
        if (!TableExists("TaskAssignments"))
        { RunSql("CREATE TABLE [dbo].[TaskAssignments](Id INT IDENTITY(1,1) PRIMARY KEY,TaskMasterId INT NOT NULL,EmployeeId INT NOT NULL,AssignedBy INT NULL,AssignedDate DATETIME2 NOT NULL DEFAULT GETDATE(),DueDate DATETIME2 NULL,Progress INT NOT NULL DEFAULT 0,Status NVARCHAR(50) NOT NULL DEFAULT 'Pending',Remarks NVARCHAR(500) NULL,CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),CONSTRAINT FK_TA_TaskMaster FOREIGN KEY(TaskMasterId) REFERENCES [dbo].[TaskMasters](Id) ON DELETE CASCADE,CONSTRAINT FK_TA_Employee FOREIGN KEY(EmployeeId) REFERENCES [dbo].[Employees](Id) ON DELETE CASCADE,CONSTRAINT FK_TA_AssignedBy FOREIGN KEY(AssignedBy) REFERENCES [dbo].[Users](Id) ON DELETE SET NULL);CREATE INDEX IX_TaskAssignments_EmployeeId ON [dbo].[TaskAssignments](EmployeeId);CREATE INDEX IX_TaskAssignments_Status ON [dbo].[TaskAssignments](Status);CREATE INDEX IX_TaskAssignments_CreatedAt ON [dbo].[TaskAssignments](CreatedAt);", "Create TaskAssignments"); }

        // 19. Add calculated columns to CashReports (all at once if missing)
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

        // 20. UserActivityLogs table
        if (!TableExists("UserActivityLogs"))
        { RunSql("CREATE TABLE [dbo].[UserActivityLogs](Id INT IDENTITY(1,1) PRIMARY KEY,UserId INT NOT NULL,Username NVARCHAR(100) NOT NULL DEFAULT '',EmployeeName NVARCHAR(100) NOT NULL DEFAULT '',Controller NVARCHAR(100) NOT NULL DEFAULT '',Action NVARCHAR(100) NOT NULL DEFAULT '',PageUrl NVARCHAR(500) NOT NULL DEFAULT '',HttpMethod NVARCHAR(50) NOT NULL DEFAULT 'GET',IpAddress NVARCHAR(50) NOT NULL DEFAULT '',UserAgent NVARCHAR(500) NULL,Browser NVARCHAR(100) NULL,OperatingSystem NVARCHAR(100) NULL,Device NVARCHAR(200) NULL,QueryString NVARCHAR(200) NULL,FormAction NVARCHAR(50) NULL,StatusCode INT NOT NULL DEFAULT 200,AccessedAt DATETIME2 NOT NULL DEFAULT GETDATE(),Duration INT NULL);CREATE INDEX IX_UserActivityLogs_UserId ON [dbo].[UserActivityLogs](UserId);CREATE INDEX IX_UserActivityLogs_AccessedAt ON [dbo].[UserActivityLogs](AccessedAt);CREATE INDEX IX_UserActivityLogs_Controller ON [dbo].[UserActivityLogs](Controller);CREATE INDEX IX_UserActivityLogs_IpAddress ON [dbo].[UserActivityLogs](IpAddress);CREATE INDEX IX_UserActivityLogs_Username ON [dbo].[UserActivityLogs](Username);", "Create UserActivityLogs"); }

        // 20b. Fix UserActivityLogs column mismatch (old table may have CreatedAt instead of AccessedAt, or missing Id)
        if (TableExists("UserActivityLogs"))
        {
            // If Id column is missing, the table schema is completely wrong — recreate it
            if (!ColumnExists("UserActivityLogs", "Id"))
            {
                RunSql("DROP TABLE [dbo].[UserActivityLogs]", "Drop broken UserActivityLogs");
                RunSql("CREATE TABLE [dbo].[UserActivityLogs](Id INT IDENTITY(1,1) PRIMARY KEY,UserId INT NOT NULL,Username NVARCHAR(100) NOT NULL DEFAULT '',EmployeeName NVARCHAR(100) NOT NULL DEFAULT '',Controller NVARCHAR(100) NOT NULL DEFAULT '',Action NVARCHAR(100) NOT NULL DEFAULT '',PageUrl NVARCHAR(500) NOT NULL DEFAULT '',HttpMethod NVARCHAR(50) NOT NULL DEFAULT 'GET',IpAddress NVARCHAR(50) NOT NULL DEFAULT '',UserAgent NVARCHAR(500) NULL,Browser NVARCHAR(100) NULL,OperatingSystem NVARCHAR(100) NULL,Device NVARCHAR(200) NULL,QueryString NVARCHAR(200) NULL,FormAction NVARCHAR(50) NULL,StatusCode INT NOT NULL DEFAULT 200,AccessedAt DATETIME2 NOT NULL DEFAULT GETDATE(),Duration INT NULL);CREATE INDEX IX_UserActivityLogs_UserId ON [dbo].[UserActivityLogs](UserId);CREATE INDEX IX_UserActivityLogs_AccessedAt ON [dbo].[UserActivityLogs](AccessedAt);CREATE INDEX IX_UserActivityLogs_Controller ON [dbo].[UserActivityLogs](Controller);CREATE INDEX IX_UserActivityLogs_IpAddress ON [dbo].[UserActivityLogs](IpAddress);CREATE INDEX IX_UserActivityLogs_Username ON [dbo].[UserActivityLogs](Username);", "Recreate UserActivityLogs with correct schema");
            }
            else if (!ColumnExists("UserActivityLogs", "AccessedAt"))
            {
                // Table has Id but missing AccessedAt — add it
                if (ColumnExists("UserActivityLogs", "CreatedAt"))
                {
                    // Old column was named CreatedAt — add AccessedAt and copy data
                    RunSql("ALTER TABLE [dbo].[UserActivityLogs] ADD [AccessedAt] DATETIME2 NULL", "Add AccessedAt column");
                    RunSql("UPDATE [dbo].[UserActivityLogs] SET [AccessedAt] = [CreatedAt] WHERE [AccessedAt] IS NULL", "Copy CreatedAt to AccessedAt");
                    RunSql("ALTER TABLE [dbo].[UserActivityLogs] ALTER COLUMN [AccessedAt] DATETIME2 NOT NULL", "Make AccessedAt NOT NULL");
                    // Add index if missing
                    RunSql("CREATE INDEX IX_UserActivityLogs_AccessedAt ON [dbo].[UserActivityLogs](AccessedAt)", "Add AccessedAt index");
                }
                else
                {
                    RunSql("ALTER TABLE [dbo].[UserActivityLogs] ADD [AccessedAt] DATETIME2 NOT NULL DEFAULT GETDATE()", "Add AccessedAt column with default");
                    RunSql("CREATE INDEX IX_UserActivityLogs_AccessedAt ON [dbo].[UserActivityLogs](AccessedAt)", "Add AccessedAt index");
                }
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
app.UseExceptionHandler(appBuilder =>
{
    appBuilder.Run(async context =>
    {
        var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        var errorMsg = exception?.GetBaseException().Message ?? "Unknown error";
        var stackTrace = exception?.GetBaseException().StackTrace ?? "";

        // Log to console
        Console.Error.WriteLine($"[ERROR] {errorMsg}\n{stackTrace}");

        // Write detailed error to response so user can see it
        context.Response.StatusCode = 500;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync($@"
<html><head><style>
body {{ font-family: 'Segoe UI', sans-serif; background: #1a1a2e; color: #eee; padding: 40px; }}
.error-box {{ background: #16213e; border: 1px solid #e94560; border-radius: 12px; padding: 30px; max-width: 900px; margin: 0 auto; }}
h2 {{ color: #e94560; margin-top: 0; }}
p {{ font-size: 15px; line-height: 1.6; }}
pre {{ background: #0f3460; padding: 15px; border-radius: 8px; overflow-x: auto; font-size: 13px; color: #a8d8ea; }}
.hint {{ color: #ffc107; margin-top: 20px; font-size: 14px; }}
</style></head><body>
<div class='error-box'>
<h2>Error Details</h2>
<p><strong>Message:</strong> {System.Net.WebUtility.HtmlEncode(errorMsg)}</p>
<p><strong>Type:</strong> {System.Net.WebUtility.HtmlEncode(exception?.GetBaseException().GetType().FullName ?? "")}</p>
<pre>{System.Net.WebUtility.HtmlEncode(stackTrace)}</pre>
<p class='hint'>Visit <a href='/diag' style='color:#ffc107'>/diag</a> to check database table status</p>
</div></body></html>");
    });
});
if (!app.Environment.IsDevelopment())
{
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
