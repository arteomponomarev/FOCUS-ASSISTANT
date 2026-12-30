using Focus.Domain.Enums;

namespace Focus.Domain.Entities;

public static class ActivityRules
{
    public const string SitePrefix = "site:";

    public static bool IsBrowser(string? process) => process is "chrome" or "msedge";

    public static bool TryDomain(string? value, out string? domain)
    {
        domain = value?.Trim().ToLowerInvariant();
        if (domain is null)
            return true;
        if (domain.StartsWith("www.", StringComparison.Ordinal))
            domain = domain[4..];
        return domain.Length <= 195 && domain.Contains('.') && !domain.EndsWith('.') &&
            domain.Split('.').All(label => label.Length is > 0 and <= 63 && !label.StartsWith('-') && !label.EndsWith('-')) &&
            char.IsAsciiLetter(domain[domain.LastIndexOf('.') + 1]) &&
            domain.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.') &&
            Uri.CheckHostName(domain) == UriHostNameType.Dns;
    }

    public static bool TryRule(string? value, out string? key)
    {
        var input = value?.Trim();
        if (input?.StartsWith(SitePrefix, StringComparison.OrdinalIgnoreCase) != true)
            return ProcessIdentity.TryNormalize(input, out key);
        key = null;
        if (!TryDomain(input[SitePrefix.Length..], out var domain))
            return false;
        key = SitePrefix + domain;
        return true;
    }

    // Only the configured suffix leaves the device, never an arbitrary visited hostname.
    public static string? MatchSite(IReadOnlyDictionary<string, ProcessCategory>? rules, string? process, string? host)
    {
        if (rules is null || !IsBrowser(process) || host is null)
            return null;
        while (true)
        {
            if (rules.ContainsKey(SitePrefix + host))
                return host;
            var dot = host.IndexOf('.');
            if (dot < 0)
                return null;
            host = host[(dot + 1)..];
        }
    }

    public static ProcessCategory? Resolve(IReadOnlyDictionary<string, ProcessCategory>? rules, string? process, string? site)
    {
        if (rules is null || process is null)
            return null;
        if (site is not null && rules.TryGetValue(SitePrefix + site, out var category))
            return category;
        return rules.TryGetValue(process, out category) ? category : null;
    }
}
