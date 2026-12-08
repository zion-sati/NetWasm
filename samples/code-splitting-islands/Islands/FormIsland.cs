// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// The form island: an order form whose validation runs in C#. Regular expressions and number parsing, which only
// this island uses.
public static class FormIsland
{
    private static readonly Regex Email = new(@"^[^@\s]+@[^@\s]+\.[a-z]{2,}$", RegexOptions.IgnoreCase);

    public static string Mount(string elementId)
    {
        var id = Html.Encode(elementId);
        return "<h3>Order</h3><form id=\"" + id + "-form\" novalidate>" +
            "<label>Email <input name=\"email\" value=\"ada@example.com\"></label>" +
            "<label>Product number <input name=\"product\" value=\"12\"></label>" +
            "<label>Quantity <input name=\"quantity\" value=\"3\"></label>" +
            "<button>Place order</button></form><p id=\"" + id + "-verdict\"></p>";
    }

    public static string Submit(string email, string productNumber, string quantityText)
    {
        var problems = new List<string>();
        if (!Email.IsMatch(email.Trim())) problems.Add("the email address is not valid");
        var product = int.TryParse(productNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? Catalog.Products.FirstOrDefault(item => item.Id == id)
            : null;
        if (product is null) problems.Add("there is no product with that number");
        if (!int.TryParse(quantityText, NumberStyles.None, CultureInfo.InvariantCulture, out var quantity) ||
            quantity < 1)
        {
            problems.Add("give a quantity of at least 1");
        }
        else if (product is not null && quantity > product.Stock)
        {
            problems.Add($"only {product.Stock} in stock");
        }
        if (problems.Count > 0) return "Not ordered: " + string.Join("; ", problems) + ".";
        var total = Math.Round(product!.Price * quantity, 2);
        return string.Create(CultureInfo.InvariantCulture,
            $"Ordered {quantity} × {Html.Encode(product.Name)} for {total:F2}, confirmation to " +
            $"{Html.Encode(email.Trim().ToLowerInvariant())}.");
    }
}
