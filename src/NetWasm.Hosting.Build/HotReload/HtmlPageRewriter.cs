// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using System.Text.RegularExpressions;

namespace NetWasm.Hosting.Build.HotReload;

// Puts the module's tag as early into an HTML document as it can stand: first in the head, but after a base, which its
// address may need, and after import maps, which some browsers ignore once a module has loaded.
internal sealed partial class HtmlPageRewriter : ISiteFileRewriter
{
    private const string Attributes = """(?>[^>"']|"[^"]*"|'[^']*')*""";

    public string? Rewrite(HotReloadSiteFile file, string moduleSitePath)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (Path.GetExtension(file.SitePath).ToLowerInvariant() is not (".html" or ".htm")) return null;
        // Every byte is a character of its own, so a page of any encoding that holds ASCII keeps its content.
        var page = File.ReadAllText(file.SourcePath, Encoding.Latin1);
        int? at = null;
        string? baseAddress = null;
        foreach (Match match in Marks().Matches(page))
        {
            if (match.Groups["start"].Success) at = match.Index + match.Length;
            else if (match.Groups["base"] is { Success: true } tag && Address().Match(tag.Value) is { Success: true } address)
                (at, baseAddress) = (match.Index + match.Length, address.Groups["value"].Value);
            else if (match.Groups["script"] is { Success: true } script && ImportMap().IsMatch(script.Value))
                at = match.Index + match.Length;
        }
        // Without any of them it is a part of a page, for a script to read.
        if (at is not { } position) return null;
        var source = RelativeAddress.From(AddressedFrom(file.SitePath, baseAddress), moduleSitePath);
        return page.Insert(position, $"<script type=\"module\" src=\"{source}\"></script>");
    }

    // The path that the page's relative addresses start from. A base with a whole path names the site's root, wherever it is served.
    private static string AddressedFrom(string page, string? baseAddress)
    {
        if (baseAddress is null) return page;
        if (baseAddress.StartsWith('/') || !Uri.TryCreate(new Uri("http://site/" + page), baseAddress, out var address) ||
            address.Host != "site") return "";
        return Uri.UnescapeDataString(address.AbsolutePath[1..]);
    }

    // Comments and scripts are matched whole, since a tag in one of them is none.
    [GeneratedRegex("<!--.*?-->|(?<start><(?:!doctype|html|head)\\b" + Attributes + ">)|(?<base><base\\b" + Attributes +
        ">)|(?<script><script\\b" + Attributes + ">).*?</script\\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Marks();

    [GeneratedRegex("""\shref\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)'|(?<value>[^\s>"']+))""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Address();

    [GeneratedRegex("""\stype\s*=\s*["']?importmap\b""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImportMap();
}
