using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace DailyApi.Tests;

/// <summary>Runs the real API in memory, with fake sources and a clock the test controls.</summary>
internal sealed class ApiFactory(params (string Key, string Value)[] settings) : WebApplicationFactory<Program>
{
    public const string ClientIpHeader = "Test-Client-Ip";

    public FakeFrankfurter Frankfurter { get; } = new();

    public FakeOpenMeteo OpenMeteo { get; } = new();

    public FakeOpenMeteo OpenMeteoPlaces { get; } = new() { Respond = _ => FakeAnswers.Json(FakeOpenMeteo.Places) };

    public FakeAlertFeeds AlertFeeds { get; } = new();

    public FakeClock Clock { get; } = new();

    /// <summary>The same API, whose logs the test can read.</summary>
    public WebApplicationFactory<Program> WithLogs(RecordedLogs logs) =>
        WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => new NoInternet()));
            services.AddHttpClient("FrankfurterSource").ConfigurePrimaryHttpMessageHandler(() => Frankfurter);
            services.AddHttpClient("OpenMeteoSource").ConfigurePrimaryHttpMessageHandler(() => OpenMeteo);
            services.AddHttpClient("OpenMeteoPlaceSource").ConfigurePrimaryHttpMessageHandler(() => OpenMeteoPlaces);
            services.AddHttpClient("MeteoMadagascarSource").ConfigurePrimaryHttpMessageHandler(() => AlertFeeds);
            services.AddSingleton<IStartupFilter, ClientIpFilter>();
        });
    }

    /// <summary>Tests never use the internet: a source without a fake fails and says so.</summary>
    private sealed class NoInternet : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException($"No fake answers for {request.RequestUri}.");
    }

    /// <summary>The in-memory server has no network address, so tests give one in a header.</summary>
    private sealed class ClientIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress =
                    IPAddress.Parse(context.Request.Headers[ClientIpHeader].FirstOrDefault() ?? "192.0.2.1");
                return following(context);
            });
            next(app);
        };
    }
}
