// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NetWasm.Splitting;

// A page with a home view in the main module, a reports page and a settings dialog in pieces the page fetches the
// first time it opens them (docs/code-splitting.md). Each LazyModule.LoadAsync call names its piece and a lambda; the
// build moves the code only that lambda reaches into the piece: the reports page's grouping, statistics and number
// formatting, and the dialog's regular expressions.
public static partial class Sample
{
    [JSExport]
    public static bool IsSplit() => LazyModule.IsSplit;

    // The home view: what the main module renders at once.
    [JSExport]
    public static string RenderHome(string user) =>
        "<h2>Welcome, " + Html(user) + "</h2><p>Open the reports page or the settings dialog. Each is a piece of the " +
        "program the page fetches the first time you open it.</p>";

    [JSExport]
    public static Task<string> OpenReportsPage(int seed) =>
        LazyModule.LoadAsync("reports-page", () => ReportsPage.Render(seed));

    [JSExport]
    public static Task<string> CheckSettings(string email, string name) =>
        LazyModule.LoadAsync("settings-dialog", () => SettingsDialog.Check(email, name));

    // Starts fetching a piece before it is needed, for example when the pointer moves over its button.
    [JSExport]
    public static Task Preload(string piece) => LazyModule.PreloadAsync(piece);

    internal static string Html(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}

public sealed record Sale(string Region, string Product, int Units, double Price);

public static class ReportsPage
{
    private static readonly string[] Regions = ["North", "South", "East", "West"];
    private static readonly string[] Products = ["Widgets", "Gadgets", "Gizmos"];

    public static string Render(int seed)
    {
        var random = new Random(seed);
        var sales = Enumerable.Range(0, 400)
            .Select(_ => new Sale(Regions[random.Next(Regions.Length)], Products[random.Next(Products.Length)],
                random.Next(1, 40), Math.Round(5 + random.NextDouble() * 95, 2)))
            .ToList();
        var html = new StringBuilder("<h2>Sales by region</h2><table><tr><th>Region</th><th>Units</th>" +
            "<th>Revenue</th><th>Mean price</th><th>Std. dev.</th><th>Top product</th></tr>");
        foreach (var region in sales.GroupBy(sale => sale.Region).OrderByDescending(g => g.Sum(s => s.Units * s.Price)))
        {
            var prices = region.Select(sale => sale.Price).ToArray();
            var mean = prices.Average();
            var deviation = Math.Sqrt(prices.Sum(price => (price - mean) * (price - mean)) / prices.Length);
            var top = region.GroupBy(sale => sale.Product).MaxBy(g => g.Sum(s => s.Units))!.Key;
            html.Append(CultureInfo.InvariantCulture,
                $"<tr><td>{region.Key}</td><td>{region.Sum(s => s.Units):N0}</td>" +
                $"<td>{region.Sum(s => s.Units * s.Price):C}</td><td>{mean:F2}</td><td>{deviation:F3}</td>" +
                $"<td>{top}</td></tr>");
        }
        return html.Append("</table>").ToString();
    }
}

public static partial class SettingsDialog
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[a-z]{2,}$", RegexOptions.IgnoreCase)]
    private static partial Regex Email();

    public static string Check(string email, string name)
    {
        var problems = new List<string>();
        if (!Email().IsMatch(email)) problems.Add("the email address is not valid");
        var words = Regex.Split(name.Trim(), @"\s+").Where(word => word.Length > 0).ToArray();
        if (words.Length < 2) problems.Add("give a first and a last name");
        if (words.Any(word => !char.IsUpper(word[0]))) problems.Add("start each name with a capital letter");
        return problems.Count == 0
            ? "Saved: " + Sample.Html(string.Join(" ", words)) + " &lt;" + Sample.Html(email.ToLowerInvariant()) + "&gt;"
            : "Not saved: " + string.Join("; ", problems) + ".";
    }
}
