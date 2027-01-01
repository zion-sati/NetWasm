// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Barebones;

// What the library declares because C# or a program names it, and has no code for. The library's own class NetWasm.Unsupported
// stands for it.
internal static class UnsupportedLibraryMembers
{
    public static string? Describe(string type, string member) => (type, member) switch
    {
        ("NetWasm.Unsupported", "Text") => "text made at run time: write it into an arena, arena.String($\"...\"), or into the program's own memory",
        ("NetWasm.Unsupported", "BuilderText") => "ToString() on a StringBuilder: write arena.String($\"{builder}\"), or copy its characters into a span",
        ("NetWasm.Unsupported", "ValueText") => "the text of a type that has none here: write an enum as a number, (int)value, and the other types part by part",
        ("NetWasm.Unsupported", "Digits") => "rounding to a number of digits: multiply by a power of ten, round, and divide",
        ("NetWasm.Unsupported", "Comparer") => "a comparer object: call EqualityComparer<T>.Default.Equals(x, y) and GetHashCode(x) on it with plain values",
        ("NetWasm.Unsupported", "OrderComparer") => "a comparer object: call Comparer<T>.Default.Compare(x, y) with two plain values",
        ("NetWasm.Unsupported", "Order") => "the order of a type that has none: implement IComparable<T>, or give the call a comparer",
        ("NetWasm.Unsupported", "Enumerator") => "a loop over IEnumerable<T>, which needs an object: loop over the collection itself, or over a span",
        ("System.Span`1" or "System.ReadOnlySpan`1", "ToString") => "the text of a span, which makes a string: write new string(span)",
        ("System.Span`1" or "System.ReadOnlySpan`1", "ToArray") => "ToArray(), which makes an array: create it with new, and copy the span into it",
        _ => null,
    };
}
