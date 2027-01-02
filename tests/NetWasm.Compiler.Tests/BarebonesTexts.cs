// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that compare texts, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file as part of
// the tests, and BarebonesTextCompilationTests compiles it as a barebones program.
internal static class BarebonesTexts
{
    public const int Count = 9;

    private static readonly string?[] s_texts =
    [
        null, "", "a", "b", "one", "two", "six", "ten", "red", "blue", "green", "yellow", "orange", "oranges", "\u00e9t\u00e9", "o\0e",
    ];

    // The low 4 bits choose the program, the next 4 one text, and the 4 after those another.
    public static int Run(int input)
    {
        string? text = s_texts[input >> 4 & 15];
        string? other = s_texts[input >> 8 & 15];
        return (input & 15) switch
        {
            0 => text == other ? 1 : 0,
            1 => text != other ? 1 : 0,
#pragma warning disable CA1309 // These two overloads are what is tested.
            2 => text != null && text.Equals(other) ? 1 : 0,
            3 => string.Equals(text, other) ? 1 : 0,
#pragma warning restore CA1309
            4 => Number(text),
            5 => Color(text) * 10 + Color(other),
            6 => text is "one" or "red" or null ? 1 : 0,
            7 => (text, other) == ("one", "two") ? 1 : 0,
            8 => (text, other) switch { ("a", _) => 1, (_, "b") => 2, ("", null) => 3, _ => 4 },
            _ => -1,
        };
    }

    private static int Number(string? text)
    {
        switch (text)
        {
            case "one": return 1;
            case "two": return 2;
            case "six": return 6;
            default: return 0;
        }
    }

    // Enough texts for C# to look at the length and one character first.
    private static int Color(string? text) => text switch
    {
        "red" => 1,
        "blue" => 2,
        "green" => 3,
        "yellow" => 4,
        "orange" => 5,
        "oranges" => 6,
        "\u00e9t\u00e9" => 7,
        "o\0e" => 8,
        "" => 9,
        null => 0,
        _ => -1,
    };
}
