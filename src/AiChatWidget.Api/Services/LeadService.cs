using Microsoft.Data.SqlClient;
using AiChatWidget.Api.Models;

namespace AiChatWidget.Api.Services;

/// <summary>
/// Persists captured leads to SQL Server.
/// The ChatLeads table is created automatically on first run.
/// </summary>
public class LeadService
{
    private readonly string                _connStr;
    private readonly ILogger<LeadService>  _logger;

    public LeadService(IConfiguration config, ILogger<LeadService> logger)
    {
        _connStr = config.GetConnectionString("DefaultConnection")
                   ?? throw new InvalidOperationException(
                       "Connection string 'DefaultConnection' is missing from appsettings.json");
        _logger = logger;
    }

    // ── Schema bootstrap ──────────────────────────────────────────────────────
    public async Task EnsureSchemaAsync()
    {
        const string ddl = """
            IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ChatLeads')
            CREATE TABLE ChatLeads (
                Id          INT IDENTITY(1,1) PRIMARY KEY,
                Name        NVARCHAR(200)  NULL,
                Email       NVARCHAR(500)  NOT NULL,
                Company     NVARCHAR(500)  NULL,
                Phone       NVARCHAR(50)   NULL,
                Message     NVARCHAR(MAX)  NULL,
                SessionId   NVARCHAR(100)  NULL,
                CapturedAt  DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
                IsContacted BIT            NOT NULL DEFAULT 0,
                Notes       NVARCHAR(MAX)  NULL
            );
            """;

        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(ddl, conn);
        await cmd.ExecuteNonQueryAsync();
        _logger.LogInformation("ChatLeads schema verified.");
    }

    // ── Save ──────────────────────────────────────────────────────────────────
    public async Task<int> SaveLeadAsync(LeadRequest lead)
    {
        const string sql = """
            INSERT INTO ChatLeads (Name, Email, Company, Phone, Message, SessionId)
            OUTPUT INSERTED.Id
            VALUES (@Name, @Email, @Company, @Phone, @Message, @SessionId)
            """;

        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Name",      (object?)lead.Name      ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Email",     lead.Email);
        cmd.Parameters.AddWithValue("@Company",   (object?)lead.Company   ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Phone",     (object?)lead.Phone     ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Message",   (object?)lead.Message   ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SessionId", (object?)lead.SessionId ?? DBNull.Value);

        var id = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        _logger.LogInformation("Lead saved — Id:{Id} Email:{Email}", id, lead.Email);
        return id;
    }

    // ── Query ─────────────────────────────────────────────────────────────────
    public async Task<List<LeadRecord>> GetLeadsAsync(int limit = 100, bool uncontactedOnly = false)
    {
        var where = uncontactedOnly ? "WHERE IsContacted = 0" : "";
        var sql   = $"""
            SELECT TOP (@Limit) Id, Name, Email, Company, Phone, Message,
                                SessionId, CapturedAt, IsContacted
            FROM ChatLeads
            {where}
            ORDER BY CapturedAt DESC
            """;

        var results = new List<LeadRecord>();
        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Limit", limit);

        await using var rdr = await cmd.ExecuteReaderAsync();
        while (await rdr.ReadAsync())
        {
            results.Add(new LeadRecord
            {
                Id          = (int)rdr["Id"],
                Name        = rdr["Name"]      as string,
                Email       = (string)rdr["Email"],
                Company     = rdr["Company"]   as string,
                Phone       = rdr["Phone"]     as string,
                Message     = rdr["Message"]   as string,
                SessionId   = rdr["SessionId"] as string,
                CapturedAt  = (DateTime)rdr["CapturedAt"],
                IsContacted = (bool)rdr["IsContacted"]
            });
        }
        return results;
    }

    // ── Mark contacted ────────────────────────────────────────────────────────
    public async Task MarkContactedAsync(int id)
    {
        const string sql = "UPDATE ChatLeads SET IsContacted = 1 WHERE Id = @Id";
        await using var conn = new SqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await cmd.ExecuteNonQueryAsync();
    }
}
