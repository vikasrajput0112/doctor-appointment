using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace DoctorAppointment.Api.Tests;

public class WebsiteTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("doctor-website-");
    public void Dispose() => _folder.Delete(recursive: true);

    private HttpClient CreateSite()
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "index.html"), "<h1>Hospital</h1>");
        _folder.CreateSubdirectory("assets");
        File.WriteAllText(Path.Combine(_folder.FullName, "assets", "app-1a2b.js"), "1");
        // Replaces the real website, which may have been built on this computer.
        return factory.WithWebHostBuilder(b => b.ConfigureServices((context, _) =>
            context.HostingEnvironment.WebRootFileProvider = new PhysicalFileProvider(_folder.FullName))).CreateClient();
    }

    [Fact]
    public async Task Api_serves_the_website_and_always_checks_for_a_new_version()
    {
        var site = CreateSite();
        var page = await site.GetAsync("/");
        Assert.Equal("<h1>Hospital</h1>", await page.Content.ReadAsStringAsync());
        Assert.True(page.Headers.CacheControl!.NoCache);
        Assert.Contains("frame-ancestors 'none'", page.Headers.GetValues("Content-Security-Policy").Single());

        var script = await site.GetAsync("/assets/app-1a2b.js");
        Assert.Equal(TimeSpan.FromDays(365), script.Headers.CacheControl!.MaxAge);
    }

    [Fact]
    public async Task Api_answers_are_never_cached_and_unknown_addresses_are_not_found()
    {
        var site = CreateSite();
        Assert.True((await site.GetAsync("/api/clinic")).Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.NotFound, (await site.GetAsync("/api/nothing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.GetAsync("/appsettings.json")).StatusCode);
    }
}
