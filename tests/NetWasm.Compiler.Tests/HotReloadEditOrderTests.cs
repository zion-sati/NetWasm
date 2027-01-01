// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

/// <summary>An edit is served as the first one after a whole compile, and after any served edit before it. What an edit added stays in the program.</summary>
public sealed class HotReloadEditOrderTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadEditOrder");

    [Theory]
    [InlineData("filter")]
    [InlineData("string filter")]
    [InlineData("method filter")]
    [InlineData("class filter")]
    [InlineData("box filter")]
    [InlineData("enum filter")]
    [InlineData("member filter")]
    [InlineData("string method class box enum member filter")]
    public void EachEditAfterAnotherIsServed(string order)
    {
        var (members, types, changed) = ("", "", Program);
        List<string> versions = [Source("\"n\" + value + Start(value)", "", "", Program)];
        foreach (var edit in order.Split(' '))
        {
            var (body, member, type, from, to) = Edit(edit);
            (members, types) = (members + member, types + type);
            changed = from.Length == 0 ? changed : changed.Replace(from, to, StringComparison.Ordinal);
            versions.Add(Source(body, members, types, changed));
        }

        _edits.Follow(WasmTarget.Wasm32, order, string.Join(", ", versions.Skip(1).Select(static _ => "last")), [.. versions]);
    }

    private const string Program = """
            private static string Filtered(int value) { try { return Thrown(value); } catch (System.InvalidOperationException error) when (error.Message.Length > value) { return "filter 1"; } }
            private static string Thrown(int value) => value > 0 ? throw new System.InvalidOperationException("thrown") : "none";
            private static string Named(ProbeMode mode) => mode.ToString();
            private static string Start(int value) => value < 0 ? Filtered(value) + Named(ProbeMode.Two) + new ProbeShape { Width = value }.Width : "";
        //}
        internal struct ProbeShape { public int Width; }
        internal enum ProbeMode { One, Two }

        """;

    private static (string Body, string Member, string Type, string From, string To) Edit(string name) => name switch
    {
        "string" => ("\"text 1\"", "", "", "", ""),
        "method" => ("Added1(value)", "    private static string Added1(int value) => value > 0 ? \"method 1\" : \"none\";\n", "", "", ""),
        "class" => ("new AddedPlain(value).Text", "", "internal sealed class AddedPlain(int value) { public string Text { get; } = \"plain \" + value; }\n", "", ""),
        "box" => ("((object)new ProbeShape { Width = value } is ProbeShape shape ? shape.Width : 0) + \" box\"", "", "", "", ""),
        "enum" => ("AddedMark.Second + \" mark\"", "", "internal enum AddedMark { First, Second }\n", "", ""),
        "member" => ("Named(ProbeMode.Three)", "", "", "One, Two }", "One, Two, Three }"),
        "filter" => ("Filtered(value)", "", "", "error.Message.Length > value) { return \"filter 1\"", "error.Message.Length > value + 1) { return \"filter 2\""),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    private static string Source(string body, string members, string types, string program)
    {
        var parts = program.Split("//}");
        return $$"""
            public static class EntryPoint
            {
                public static int Run(int value) { var text = Text(value); var sum = text.Length; foreach (var one in text) sum = sum * 31 + one; return sum; }

                private static string Text(int value) => {{body}};
            {{parts[0]}}{{members}}}{{parts[1]}}{{types}}
            """;
    }
}
