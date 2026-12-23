namespace Niobium.Invoicing.Portal;

public static class PortalNavigation
{
    public static string ReturnDestination(string baseUri, string? requested)
    {
        const string fallback = "customers";
        var origin = new Uri(baseUri);
        if (String.IsNullOrWhiteSpace(requested) || !Uri.TryCreate(origin, requested, out var target)
            || target.Scheme != origin.Scheme || target.Host != origin.Host || target.Port != origin.Port
            || target.UserInfo.Length != 0 || !origin.IsBaseOf(target)) return fallback;
        string relative = origin.MakeRelativeUri(target).ToString();
        // A returned login URL would create an authentication loop.
        if (relative.Split('?', '#')[0].TrimEnd('/').Equals("login", StringComparison.OrdinalIgnoreCase)) return fallback;
        return relative.Length == 0 ? "." : relative;
    }
}
