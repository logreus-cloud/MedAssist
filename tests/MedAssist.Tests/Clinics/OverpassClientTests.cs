using System.Net;
using System.Text;
using MedAssist.Core.Clinics;
using Xunit;

namespace MedAssist.Tests.Clinics;

public sealed class OverpassClientTests
{
    [Fact]
    public async Task SearchAsync_SendsFormBodyAndUserAgent()
    {
        string? capturedBody = null;
        string? capturedUserAgent = null;
        HttpMethod? capturedMethod = null;

        var handler = new StubHandler(async (req, ct) =>
        {
            capturedMethod = req.Method;
            capturedUserAgent = req.Headers.UserAgent.ToString();
            capturedBody = await req.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"elements\":[{\"type\":\"node\",\"id\":1,\"lat\":55.75,\"lon\":37.61,\"tags\":{\"amenity\":\"clinic\",\"name\":\"Клиника\"}}]}",
                    Encoding.UTF8,
                    "application/json"),
            };
        });

        using var http = new HttpClient(handler);
        var client = new OverpassClient(http, "https://overpass.example/api/interpreter");

        var clinics = await client.SearchAsync(55.75, 37.61, 2000);

        Assert.Equal(HttpMethod.Post, capturedMethod);
        Assert.Equal("MedAssistDemo/1.0", capturedUserAgent);
        Assert.NotNull(capturedBody);
        Assert.StartsWith("data=", capturedBody, StringComparison.Ordinal);
        Assert.Single(clinics);
        Assert.Equal("Клиника", clinics[0].Name);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task SearchAsync_OverloadedStatus_ThrowsFriendlyException(HttpStatusCode status)
    {
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(status)));
        using var http = new HttpClient(handler);
        var client = new OverpassClient(http);

        var ex = await Assert.ThrowsAsync<ClinicSearchException>(() => client.SearchAsync(55.75, 37.61, 1000));
        Assert.Equal("Сервис карты перегружен, попробуйте через минуту", ex.Message);
    }

    [Fact]
    public void Filter_FiltersByKindSpecialityAndSortsByDistance()
    {
        var far = new Clinic(1, "node", "Дальняя", ClinicKind.Clinic, 55.85, 37.61, null, null, null, null, ["cardiology"]);
        var near = new Clinic(2, "node", "Ближняя", ClinicKind.Clinic, 55.76, 37.61, null, null, null, null, ["cardiology", "general"]);
        var hospital = new Clinic(3, "node", "Больница", ClinicKind.Hospital, 55.751, 37.61, null, null, null, null, ["cardiology"]);

        var filtered = OverpassClient.Filter([far, near, hospital], ClinicKind.Clinic, "cardiology", 55.75, 37.61);

        Assert.Equal(["Ближняя", "Дальняя"], filtered.Select(c => c.Name).ToArray());
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
