using Microsoft.AspNetCore.HttpOverrides;

namespace DailyApi;

internal static class ProxyHeaders
{
    /// <summary>Private networks, where a proxy such as Coolify's runs. Nobody on the internet has these addresses.</summary>
    private static readonly string[] PrivateNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];

    /// <summary>Takes the visitor's address and scheme from the proxy, which ends HTTPS and calls the API over HTTP.</summary>
    public static IServiceCollection AddProxyHeaders(this IServiceCollection services) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var network in PrivateNetworks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
}
