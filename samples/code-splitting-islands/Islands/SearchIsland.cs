// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Linq;
using System.Text;

// The search island: sets the shared filter and lists the cheapest matches. LINQ filtering and ordering, which the
// table island uses too.
public static class SearchIsland
{
    public static string Mount(string elementId)
    {
        var id = Html.Encode(elementId);
        return "<h3>Find a product</h3><input id=\"" + id + "-query\" type=\"search\" " +
            "placeholder=\"steel, lamp, garden…\" autocomplete=\"off\"><div id=\"" + id + "-results\">" +
            Search("") + "</div>";
    }

    public static string Search(string query)
    {
        FilterState.Set(query);
        var matches = Catalog.Products.Where(FilterState.Matches).ToList();
        var html = new StringBuilder();
        html.Append(CultureInfo.InvariantCulture, $"<p>{matches.Count} of {Catalog.Products.Count} products</p><ul>");
        foreach (var product in matches.OrderBy(product => product.Price).ThenBy(product => product.Id).Take(6))
        {
            html.Append(CultureInfo.InvariantCulture,
                $"<li>#{product.Id} {Html.Encode(product.Name)} <small>{product.Category}</small> " +
                $"<b>{product.Price:F2}</b></li>");
        }
        return html.Append("</ul>").ToString();
    }
}
