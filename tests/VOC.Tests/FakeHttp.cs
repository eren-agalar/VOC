using System.Net;

namespace VOC.Tests;

/// <summary>İstekleri kaydeden, URL'deki "action" değerine göre fixture dönen sahte handler.</summary>
public sealed class FakeHttp : HttpMessageHandler
{
    public List<Uri> Requests { get; } = new();
    public Dictionary<string, string> Responses { get; } = new(); // action ("" = auth) → fixture adı

    public static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "xtream", name + ".json"));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add(request.RequestUri!);
        var q = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query);
        var action = q["action"] ?? "";
        var body = Responses.TryGetValue(action, out var f) ? Fixture(f) : "[]";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }
}
