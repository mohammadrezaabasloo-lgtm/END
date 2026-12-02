using Microsoft.Data.Sqlite;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WallcretePM.Data;

namespace WallcretePM.Services;

public sealed record GhasedakSendResult(bool Success, string Message, string? MessageId, string RawResponse);

public static class GhasedakSmsService
{
    private const string SendUrl = "https://gateway.ghasedak.me/rest/api/v1/WebService/SendSingleSMS";
    private const string AccountUrl = "https://gateway.ghasedak.me/rest/api/v1/WebService/GetAccountInformation";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static void SaveSettings(string apiKey, string sender, string adminMobile, int leadDays, bool enabled)
    {
        Set("SmsProvider", "Ghasedak");
        if (!string.IsNullOrWhiteSpace(apiKey)) Set("SmsApiKeyProtected", Protect(apiKey.Trim()));
        Set("SmsSender", sender.Trim());
        Set("SmsAdminMobile", NormalizeMobile(adminMobile));
        Set("SmsLeadDays", Math.Clamp(leadDays, 0, 30).ToString());
        Set("SmsEnabled", enabled ? "1" : "0");
    }

    public static (string ApiKey, string Sender, string AdminMobile, int LeadDays, bool Enabled) LoadSettings()
    {
        var key = Get("SmsApiKeyProtected");
        var lead = int.TryParse(Get("SmsLeadDays"), out var d) ? Math.Clamp(d, 0, 30) : 3;
        return (string.IsNullOrEmpty(key) ? "" : Unprotect(key), Get("SmsSender"), Get("SmsAdminMobile"), lead, Get("SmsEnabled") == "1");
    }

    public static async Task<GhasedakSendResult> SendAsync(string receptor, string message, string category, string? referenceKey = null, CancellationToken cancellationToken = default)
    {
        var settings = LoadSettings();
        if (string.IsNullOrWhiteSpace(settings.ApiKey)) throw new InvalidOperationException("کلید API قاصدک ثبت نشده است.");
        receptor = NormalizeMobile(receptor);
        if (receptor.Length != 11 || !receptor.StartsWith("09")) throw new ArgumentException("شماره گیرنده باید با قالب 09xxxxxxxxx وارد شود.");
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("متن پیامک خالی است.");

        using var request = new HttpRequestMessage(HttpMethod.Post, SendUrl);
        request.Headers.Add("ApiKey", settings.ApiKey);
        request.Headers.Accept.ParseAdd("application/json");
        var payload = new Dictionary<string, object?>
        {
            ["receptor"] = receptor,
            ["message"] = message,
            ["clientReferenceId"] = Guid.NewGuid().ToString("N"),
            ["udh"] = false
        };
        if (!string.IsNullOrWhiteSpace(settings.Sender)) payload["lineNumber"] = settings.Sender;
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        string raw = "";
        try
        {
            using var response = await Client.SendAsync(request, cancellationToken);
            raw = await response.Content.ReadAsStringAsync(cancellationToken);
            var success = false; string providerMessage = ""; string? messageId = null;
            try
            {
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
                success = root.TryGetProperty("IsSuccess", out var ok) && ok.ValueKind == JsonValueKind.True;
                providerMessage = root.TryGetProperty("Message", out var msg) ? msg.ToString() : "";
                if (root.TryGetProperty("Data", out var data) && data.ValueKind == JsonValueKind.Object && data.TryGetProperty("MessageId", out var id)) messageId = id.ToString();
            }
            catch (JsonException) { providerMessage = "پاسخ سرویس قابل پردازش نیست."; }
            if (!response.IsSuccessStatusCode) { success = false; providerMessage = $"خطای HTTP {(int)response.StatusCode}: {providerMessage}"; }
            Log(receptor, message, category, success ? "پذیرفته‌شده توسط قاصدک" : "ناموفق", messageId, raw, referenceKey);
            return new GhasedakSendResult(success, string.IsNullOrWhiteSpace(providerMessage) ? (success ? "درخواست ارسال توسط قاصدک پذیرفته شد." : "ارسال ناموفق بود.") : providerMessage, messageId, raw);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Log(receptor, message, category, "خطای ارتباط", null, ex.Message, referenceKey);
            throw new InvalidOperationException("ارتباط با درگاه قاصدک برقرار نشد: " + ex.Message, ex);
        }
    }

    public static async Task<string> GetAccountInformationAsync(CancellationToken cancellationToken = default)
    {
        var settings = LoadSettings();
        if (string.IsNullOrWhiteSpace(settings.ApiKey)) throw new InvalidOperationException("کلید API قاصدک ثبت نشده است.");
        using var request = new HttpRequestMessage(HttpMethod.Get, AccountUrl);
        request.Headers.Add("ApiKey", settings.ApiKey);
        using var response = await Client.SendAsync(request, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        if (root.TryGetProperty("IsSuccess", out var ok) && ok.ValueKind == JsonValueKind.True && root.TryGetProperty("Data", out var data))
        {
            var credit = data.TryGetProperty("Credit", out var c) ? c.ToString() : "نامشخص";
            var plan = data.TryGetProperty("Plan", out var p) ? p.ToString() : "نامشخص";
            return $"اعتبار: {credit} | طرح: {plan}";
        }
        return root.TryGetProperty("Message", out var msg) ? msg.ToString() : "پاسخ نامعتبر از قاصدک";
    }

    public static string NormalizeMobile(string value) => new string((value ?? "").Where(char.IsDigit).ToArray()).Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4").Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");

    public static bool HasReference(string referenceKey)
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT EXISTS(SELECT 1 FROM SmsLog WHERE ReferenceKey=$r AND Status='پذیرفته‌شده توسط قاصدک')";
        cmd.Parameters.AddWithValue("$r", referenceKey);
        return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
    }

    private static void Log(string receptor, string message, string category, string status, string? messageId, string response, string? referenceKey)
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO SmsLog(CreatedAt,Receptor,Message,Category,Status,ProviderMessageId,ProviderResponse,ReferenceKey) VALUES($at,$to,$msg,$cat,$status,$id,$response,$ref) ON CONFLICT(ReferenceKey) DO UPDATE SET CreatedAt=excluded.CreatedAt,Status=excluded.Status,ProviderMessageId=excluded.ProviderMessageId,ProviderResponse=excluded.ProviderResponse";
        cmd.Parameters.AddWithValue("$at", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.Parameters.AddWithValue("$to", receptor); cmd.Parameters.AddWithValue("$msg", message);
        cmd.Parameters.AddWithValue("$cat", category); cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$id", (object?)messageId ?? DBNull.Value); cmd.Parameters.AddWithValue("$response", response);
        cmd.Parameters.AddWithValue("$ref", (object?)referenceKey ?? DBNull.Value); cmd.ExecuteNonQuery();
    }

    private static void Set(string key, string value)
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO AppSettings(Key,Value) VALUES($k,$v) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value";
        cmd.Parameters.AddWithValue("$k", key); cmd.Parameters.AddWithValue("$v", value); cmd.ExecuteNonQuery();
    }
    private static string Get(string key)
    {
        using var c = Database.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Value FROM AppSettings WHERE Key=$k"; cmd.Parameters.AddWithValue("$k", key);
        return Convert.ToString(cmd.ExecuteScalar()) ?? "";
    }
    private static string Protect(string value) => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
    private static string Unprotect(string value)
    {
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { return ""; }
    }
}
