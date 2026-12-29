using System;

namespace HoryTweaks;

internal static class RegionLabel
{
    internal static bool Matches(string host, string domain)
    {
        var name = host.AsSpan();
        int port = name.LastIndexOf(':');
        if (port > 0 && ushort.TryParse(name[(port + 1)..], out _)) name = name[..port];
        name = name.TrimEnd('.');
        return name.EndsWith(domain, StringComparison.OrdinalIgnoreCase) &&
            (name.Length == domain.Length || name[^(domain.Length + 1)] == '.');
    }

    internal static string Official(string name) => name switch
    {
        "North America" => "Server: NA",
        "Europe" => "Server: EU",
        "Asia" => "Server: AS",
        _ => name
    };

    internal static string Custom(string name, string host)
    {
        if (Matches(host, "aumods.us") || Matches(host, "duikbo.at"))
            return host.Contains("au-eu", StringComparison.OrdinalIgnoreCase) ? "Server: MEU" :
                host.Contains("au-as", StringComparison.OrdinalIgnoreCase) ? "Server: MAS" : "Server: MNA";
        return name.Contains("Niko", StringComparison.OrdinalIgnoreCase) ? name.Replace("233(", "-").TrimEnd(')') : name;
    }
}
