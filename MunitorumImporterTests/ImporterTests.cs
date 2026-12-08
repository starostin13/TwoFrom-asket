using System.Net;
using ArmyGeneratorMaui;
using Xunit;

namespace MunitorumImporterTests;

public class ImporterTests
{
    private const string Origin = "https://mfm.warhammer-community.com";

    [Theory]
    [InlineData("http://mfm.warhammer-community.com/en")]
    [InlineData("https://mfm.warhammer-community.com:444/en")]
    [InlineData("https://mfm.warhammer-community.com.evil.example/en")]
    [InlineData("https://evil.example/en")]
    [InlineData("https://user@mfm.warhammer-community.com/en")]
    public async Task RejectsUntrustedInitialUrlsBeforeRequest(string url)
    {
        var handler = new StubHandler(_ => throw new Exception("Unexpected request"));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            MunitorumImporter.GetHtmlAsync(client, new Uri(url), CancellationToken.None));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("//evil.example/path")]
    [InlineData("http://mfm.warhammer-community.com/path")]
    [InlineData("https://mfm.warhammer-community.com:444/path")]
    [InlineData("https://mfm.warhammer-community.com.evil.example/path")]
    public async Task RejectsUntrustedRedirectBeforeRequest(string location)
    {
        var handler = new StubHandler(_ => Redirect(location));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            MunitorumImporter.GetHtmlAsync(client, new Uri(Origin + "/en"), CancellationToken.None));
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(301)]
    [InlineData(302)]
    [InlineData(303)]
    [InlineData(307)]
    [InlineData(308)]
    public async Task ValidatesEachRedirectStatus(int status)
    {
        var handler = new StubHandler(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)status);
            response.Headers.Location = new Uri("https://evil.example/");
            return response;
        });
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            MunitorumImporter.GetHtmlAsync(client, new Uri(Origin + "/en"), CancellationToken.None));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task FollowsRelativeAndSameOriginRedirects()
    {
        var handler = new StubHandler(uri => uri.AbsolutePath switch
        {
            "/en" => Redirect("/en/faction"),
            "/en/faction" => Redirect(Origin + ":443/final"),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("result") }
        });
        using var client = new HttpClient(handler);

        var result = await MunitorumImporter.GetHtmlAsync(client, new Uri(Origin + "/en"), CancellationToken.None);

        Assert.Equal("result", result);
        Assert.Equal(new[] { "/en", "/en/faction", "/final" }, handler.Requests.Select(uri => uri.AbsolutePath));
    }

    [Fact]
    public async Task RejectsRedirectWithoutLocation()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Redirect));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            MunitorumImporter.GetHtmlAsync(client, new Uri(Origin + "/en"), CancellationToken.None));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task StopsRedirectLoops()
    {
        var handler = new StubHandler(_ => Redirect("/en"));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            MunitorumImporter.GetHtmlAsync(client, new Uri(Origin + "/en"), CancellationToken.None));
        Assert.Equal(11, handler.Requests.Count);
    }

    [Fact]
    public async Task PropagatesFailedResponses()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            MunitorumImporter.GetHtmlAsync(client, new Uri(Origin + "/en"), CancellationToken.None));
    }

    private static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Redirect);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    private sealed class StubHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request.RequestUri!));
        }
    }
}
