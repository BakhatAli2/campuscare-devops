using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace CampusCare.Shared;
public record NoticeView(long Id, string Text, bool Read);
public interface IOfflineStore
{
    Task<Session?> Restore();
    Task Save(Session? session);
    Task<Ticket[]> Read(Guid student);
    Task Write(Guid student, Ticket[] tickets);
}
public sealed class ApiClient(HttpClient http)
{
    public Uri BaseAddress => http.BaseAddress!;
    public Session? Session { get; set; }
    public async Task<T> Get<T>(string path) => (await Send<T>(HttpMethod.Get, path))!;
    public async Task<T?> Send<T>(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (Session is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Session.Token);
        using var response = await http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var message = await response.Content.ReadAsStringAsync();
            if (!message.StartsWith('"')) message = "";
            else message = System.Text.Json.JsonSerializer.Deserialize<string>(message) ?? "";
            throw new HttpRequestException(message.Length > 0 ? message : $"Request failed ({(int)response.StatusCode}).", null, response.StatusCode);
        }
        if (response.Content.Headers.ContentType?.MediaType != "application/json") return default;
        return await response.Content.ReadFromJsonAsync<T>();
    }
}
