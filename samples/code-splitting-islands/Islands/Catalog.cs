// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;

// What the islands share: the catalog they show, and the filter the search island sets and the table island reads.
// In the split build both live once in the main module, so the islands share them as C# objects; separately built
// islands each have their own copy, and the page passes the filter between them.
public sealed record Product(int Id, string Name, string Category, double Price, int Stock);

public static class Catalog
{
    private static readonly string[] Categories = ["Tools", "Garden", "Kitchen", "Lighting", "Storage", "Outdoor"];
    private static readonly string[] Materials = ["Steel", "Oak", "Copper", "Bamboo", "Glass", "Linen", "Slate"];
    private static readonly string[] Things = ["Hook", "Lamp", "Shelf", "Bowl", "Planter", "Rack", "Stool", "Crate"];

    public static IReadOnlyList<Product> Products { get; } = Build();

    private static List<Product> Build()
    {
        var random = new Random(42);
        var products = new List<Product>(240);
        for (var id = 1; id <= 240; id++)
        {
            var name = Materials[random.Next(Materials.Length)] + " " + Things[random.Next(Things.Length)];
            products.Add(new Product(id, name, Categories[random.Next(Categories.Length)],
                Math.Round(4 + random.NextDouble() * 120, 2), random.Next(0, 60)));
        }
        return products;
    }
}

public static class FilterState
{
    public static string Text { get; private set; } = "";

    public static void Set(string text) => Text = (text ?? "").Trim();

    public static bool Matches(Product product) =>
        Text.Length == 0 ||
        product.Name.Contains(Text, StringComparison.OrdinalIgnoreCase) ||
        product.Category.Contains(Text, StringComparison.OrdinalIgnoreCase);
}

public static class Html
{
    public static string Encode(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
