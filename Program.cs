
using Microsoft.Data.SqlClient;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("Tracking", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors("Tracking");

string connectionString =
    @"Server=(localdb)\MSSQLLocalDB;Database=WebTrafficAnalyzerDB;Integrated Security=True;TrustServerCertificate=True;";

app.MapGet("/", () => "Web Traffic Analyzer API is running!");

app.MapPost("/api/tracking/pageview", async (
    TrackingRequest request,
    HttpContext context) =>
{
    if (string.IsNullOrWhiteSpace(request.VisitorId) ||
        string.IsNullOrWhiteSpace(request.SessionId) ||
        string.IsNullOrWhiteSpace(request.PageUrl))
    {
        return Results.BadRequest(
            "VisitorId, SessionId and PageUrl are required."
        );
    }

    string source = GetTrafficSource(request.Referrer);

    string userAgent = request.UserAgent ?? "";

    if (userAgent.Length > 500)
        userAgent = userAgent[..500];

    string device = GetDevice(userAgent);
    string browser = GetBrowser(userAgent);

    string ipAddress =
        context.Connection.RemoteIpAddress?.MapToIPv4().ToString()
        ?? "Unknown";

    try
    {
        await using var connection =
            new SqlConnection(connectionString);

        await connection.OpenAsync();

        await using var transaction =
            await connection.BeginTransactionAsync();

        try
        {
            string sessionQuery = @"
                IF EXISTS (
                    SELECT 1
                    FROM TrackingSessions
                    WHERE SessionId = @SessionId
                )
                BEGIN
                    UPDATE TrackingSessions
                    SET
                        LastSeenAt = SYSUTCDATETIME(),
                        IPAddress = @IPAddress,
                        Device = @Device,
                        Browser = @Browser,
                        UserAgent = @UserAgent
                    WHERE SessionId = @SessionId;
                END
                ELSE
                BEGIN
                    INSERT INTO TrackingSessions
                    (
                        SessionId,
                        VisitorId,
                        Referrer,
                        Source,
                        IPAddress,
                        Device,
                        Browser,
                        UserAgent
                    )
                    VALUES
                    (
                        @SessionId,
                        @VisitorId,
                        @Referrer,
                        @Source,
                        @IPAddress,
                        @Device,
                        @Browser,
                        @UserAgent
                    );
                END";

            await using (var command = new SqlCommand(
                sessionQuery,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.AddWithValue(
                    "@SessionId", request.SessionId);

                command.Parameters.AddWithValue(
                    "@VisitorId", request.VisitorId);

                command.Parameters.AddWithValue(
                    "@Referrer",
                    (object?)request.Referrer ?? DBNull.Value);

                command.Parameters.AddWithValue(
                    "@Source", source);

                command.Parameters.AddWithValue(
                    "@IPAddress", ipAddress);

                command.Parameters.AddWithValue(
                    "@Device", device);

                command.Parameters.AddWithValue(
                    "@Browser", browser);

                command.Parameters.AddWithValue(
                    "@UserAgent", userAgent);

                await command.ExecuteNonQueryAsync();
            }

            string pageQuery = @"
                INSERT INTO TrackingPageViews
                (
                    SessionId,
                    VisitorId,
                    PageURL,
                    PageTitle
                )
                VALUES
                (
                    @SessionId,
                    @VisitorId,
                    @PageURL,
                    @PageTitle
                )";

            await using (var command = new SqlCommand(
                pageQuery,
                connection,
                (SqlTransaction)transaction))
            {
                command.Parameters.AddWithValue(
                    "@SessionId", request.SessionId);

                command.Parameters.AddWithValue(
                    "@VisitorId", request.VisitorId);

                command.Parameters.AddWithValue(
                    "@PageURL", request.PageUrl);

                command.Parameters.AddWithValue(
                    "@PageTitle",
                    (object?)request.PageTitle ?? DBNull.Value);

                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();

            return Results.Ok(new
            {
                message = "Page view tracked successfully",
                source,
                device,
                browser,
                ipAddress
            });
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
    catch (Exception ex)
    {
        return Results.Problem(
            title: "Tracking failed",
            detail: ex.Message,
            statusCode: 500
        );
    }
});

app.MapGet("/api/tracking/summary", async () =>
{
    await using var connection =
        new SqlConnection(connectionString);

    await connection.OpenAsync();

    string query = @"
        WITH SessionCounts AS
        (
            SELECT SessionId, COUNT(*) AS PageCount
            FROM TrackingPageViews
            GROUP BY SessionId
        )
        SELECT
            (SELECT COUNT(DISTINCT VisitorId)
             FROM TrackingSessions) AS TotalVisitors,

            (SELECT COUNT(*)
             FROM TrackingPageViews) AS TotalPageViews,

            (SELECT COUNT(*)
             FROM TrackingSessions) AS TotalSessions,

            COALESCE(
                (SELECT
                    100.0 * SUM(
                        CASE WHEN PageCount = 1
                        THEN 1 ELSE 0 END
                    ) / NULLIF(COUNT(*), 0)
                 FROM SessionCounts), 0
            ) AS BounceRate";

    await using var command =
        new SqlCommand(query, connection);

    await using var reader =
        await command.ExecuteReaderAsync();

    if (await reader.ReadAsync())
    {
        return Results.Ok(new
        {
            totalVisitors = reader.GetInt32(0),
            totalPageViews = reader.GetInt32(1),
            totalSessions = reader.GetInt32(2),
            bounceRate = Math.Round(reader.GetDouble(3), 2)
        });
    }

    return Results.Ok(new
    {
        totalVisitors = 0,
        totalPageViews = 0,
        totalSessions = 0,
        bounceRate = 0
    });
});

app.Run();

static string GetTrafficSource(string? referrer)
{
    if (string.IsNullOrWhiteSpace(referrer))
        return "Direct";

    if (!Uri.TryCreate(
        referrer, UriKind.Absolute, out Uri? uri))
        return "Referral";

    string host = uri.Host.ToLowerInvariant();

    if (host.Contains("google."))
        return "Google";

    if (host.Contains("facebook.") ||
        host.Contains("instagram.") ||
        host.Contains("linkedin.") ||
        host.Contains("twitter.") ||
        host.Contains("tiktok."))
        return "Social Media";

    return "Referral";
}

static string GetDevice(string userAgent)
{
    string ua = userAgent.ToLowerInvariant();

    if (ua.Contains("ipad") ||
        ua.Contains("tablet"))
        return "Tablet";

    if (ua.Contains("mobile") ||
        ua.Contains("android") ||
        ua.Contains("iphone"))
        return "Mobile";

    return "Desktop";
}

static string GetBrowser(string userAgent)
{
    string ua = userAgent.ToLowerInvariant();

    if (ua.Contains("edg/"))
        return "Microsoft Edge";

    if (ua.Contains("opr/") ||
        ua.Contains("opera"))
        return "Opera";

    if (ua.Contains("firefox/"))
        return "Firefox";

    if (ua.Contains("chrome/"))
        return "Google Chrome";

    if (ua.Contains("safari/"))
        return "Safari";

    return "Other";
}

public class TrackingRequest
{
    public string VisitorId { get; set; } = "";
    public string SessionId { get; set; } = "";
    public string PageUrl { get; set; } = "";
    public string? PageTitle { get; set; }
    public string? Referrer { get; set; }
    public string? UserAgent { get; set; }
}
