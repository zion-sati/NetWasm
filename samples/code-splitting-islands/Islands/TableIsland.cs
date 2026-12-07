// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Linq;
using System.Text;

// The chart-like table island: stock and value by category for the products the shared filter matches, with a meter
// per row. LINQ grouping, sums and averages, and number formatting.
public static class TableIsland
{
    public static string Mount(string elementId) =>
        "<h3>Stock by category</h3><div id=\"" + Html.Encode(elementId) + "-body\">" + Render() + "</div>";

    public static string Render()
    {
        var rows = Catalog.Products
            .Where(FilterState.Matches)
            .GroupBy(product => product.Category)
            .Select(group => (
                Category: group.Key,
                Count: group.Count(),
                Stock: group.Sum(product => product.Stock),
                Value: group.Sum(product => product.Price * product.Stock),
                Mean: group.Average(product => product.Price)))
            .OrderByDescending(row => row.Value)
            .ToList();
        var html = new StringBuilder();
        html.Append("<p class=\"filter\">")
            .Append(FilterState.Text.Length == 0
                ? "All products"
                : "Products matching “" + Html.Encode(FilterState.Text) + "”")
            .Append("</p>");
        if (rows.Count == 0) return html.Append("<p>No products match.</p>").ToString();
        var largest = rows.Max(row => row.Value);
        html.Append("<table><tr><th>Category</th><th>Products</th><th>Stock</th><th>Mean price</th>" +
            "<th>Stock value</th><th></th></tr>");
        foreach (var row in rows)
        {
            html.Append(CultureInfo.InvariantCulture,
                $"<tr><td>{row.Category}</td><td>{row.Count}</td><td>{row.Stock:N0}</td><td>{row.Mean:F2}</td>" +
                $"<td>{row.Value:N2}</td>" +
                $"<td><meter min=\"0\" max=\"100\" value=\"{row.Value / largest * 100:F0}\"></meter></td></tr>");
        }
        return html.Append("</table>").ToString();
    }
}
