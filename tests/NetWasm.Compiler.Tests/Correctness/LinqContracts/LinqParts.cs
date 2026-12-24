// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// One part of a query as source text; {0} is what comes before it.
internal sealed record LinqPart(string Name, string Text);

// The parts the contracts cover. An operator joins the contracts by joining its table: every program that writes its
// queries out from the tables then covers it over every source and beside every other part.
internal static class LinqParts
{
    // Over `int[] data`.
    public static LinqPart[] Sources { get; } =
    [
        new("Array", "data"),
        new("List", "new List<int>(data)"),
        new("Tracked", "new Tracked(data)"),
        new("Plain", "Iterate.Plain(data)"),
        new("Guarded", "Iterate.Guarded(data)"),
    ];

    public static LinqPart[] Chains { get; } =
    [
        new("", "{0}"),
        new("Where", "{0}.Where(x => Ask.Odd(x))"),
        new("Select", "{0}.Select(x => Ask.Triple(x))"),
        new("WhereSelect", "{0}.Where(x => Ask.Odd(x)).Select(x => Ask.Triple(x))"),
        new("SelectWhere", "{0}.Select(x => Ask.Triple(x)).Where(x => Ask.Odd(x))"),
        new("WhereWhere", "{0}.Where(x => Ask.Odd(x)).Where(x => Ask.Above(x, 4))"),
        new("SelectSelect", "{0}.Select(x => Ask.Triple(x)).Select(x => Ask.Next(x))"),
        new("WhereSelectWhere", "{0}.Where(x => Ask.Odd(x)).Select(x => Ask.Next(x)).Where(x => Ask.Above(x, 4))"),
        new("WhereClosure", "{0}.Where(x => Ask.Above(x, limit))"),
        new("Take", "{0}.Take(3)"),
        new("Skip", "{0}.Skip(2)"),
        new("SkipTake", "{0}.Skip(1).Take(3)"),
        new("WhereTake", "{0}.Where(x => Ask.Odd(x)).Take(2)"),
        new("SkipSelect", "{0}.Skip(2).Select(x => Ask.Triple(x))"),
        new("SelectMany", "{0}.SelectMany(x => Iterate.Guarded([Ask.Next(x), x]))"),
        new("WhereSelectManyTake", "{0}.Where(x => Ask.Odd(x)).SelectMany(x => new[] { x, Ask.Triple(x) }).Take(3)"),
    ];

    public static LinqPart[] Ends { get; } =
    [
        new("Foreach", "foreach (var x in {0}) Log.Body(x);"),
        new("First", "Log.Result({0}.First());"),
        new("FirstMatch", "Log.Result({0}.First(x => Ask.Above(x, 6)));"),
        new("Any", "Log.Result({0}.Any());"),
        new("AnyMatch", "Log.Result({0}.Any(x => Ask.Above(x, 6)));"),
        new("Count", "Log.Result({0}.Count());"),
        new("CountMatch", "Log.Result({0}.Count(x => Ask.Above(x, 6)));"),
        new("Sum", "Log.Result({0}.Sum());"),
        new("SumOf", "Log.Result({0}.Sum(x => Ask.Next(x)));"),
        new("ToArray", "Log.Result({0}.ToArray());"),
        new("ToList", "Log.Result({0}.ToList());"),
    ];

    public static string Put(this LinqPart part, string before) => part.Text.Replace("{0}", before, StringComparison.Ordinal);
}
