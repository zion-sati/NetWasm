// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The first extension method of an assembly puts an attribute on the assembly, and the last one takes it along.
public sealed class HotReloadExtensionMethodTests(HotReloadProgramRunner programs)
{
    private const string Twice = "public static class More { public static int Twice(this int value) => value * 2; }";

    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadExtensionMethod");

    public static TheoryData<string, string, string[]> Edits { get; } = new()
    {
        { "the first and the last", "last, last, last", [Source("value"), Source("value.Twice()", Twice), Source("value"), Source("value.Twice() + 1", Twice)] },
        { "another attribute with it", "restart, restart", [Source("value"), "[assembly: System.CLSCompliant(false)] " + Source("value.Twice()", Twice), Source("value")] },
        // The class gets the attribute too.
        { "the first and the last of a class that stays", "last, last, last", [Source("More.One()", Plain), Source("value.Twice() + More.One()", Extended), Source("More.One() + 1", Plain), Source("value.Twice()", Extended)] },
        { "of a class beside others", "last, last", [Source("value.Twice() + Others.Two()", Twice + Others), Source("value.Twice() + 3.Thrice()", Twice + Others.Replace("}", "public static int Thrice(this int value) => value * 3; }", StringComparison.Ordinal)),
            Source("value.Twice()", Twice + Others)] },
        { "another attribute of the class with it", "restart", [Source("More.One()", Plain), Source("value.Twice()", "[System.Obsolete] " + Extended)] },
        { "an attribute of the app by that name", "restart", [Source("value", Own), Source("value.Twice()", Own + Twice)] },
        // The answer is in the code of a method that the edit leaves as it is.
        { "an app that asks for it", "whole, whole", Asking("System.Runtime.CompilerServices.ExtensionAttribute") },
        { "an app that asks the class for it", "whole, whole", Asking("System.Runtime.CompilerServices.ExtensionAttribute", "typeof(More)", Plain, Extended) },
        { "an app that asks the class for another", "last, last", Asking("System.ObsoleteAttribute", "typeof(More)", Plain, Extended) },
        { "an app that asks for another", "last, last", Asking("System.ObsoleteAttribute") },
    };

    private const string Plain = "public static class More { public static int One() => 1; }";
    private const string Extended = "public static class More { public static int One() => 1; public static int Twice(this int value) => value * 2; }";
    private const string Others = "public static class Others { public static int Two() => 2; }";
    private const string Own = "namespace System.Runtime.CompilerServices { public sealed class ExtensionAttribute : System.Attribute; }";

    [Theory]
    [MemberData(nameof(Edits))]
    public void OnlyAnAppThatAsksForTheAttributeIsCompiledWhole(string name, string served, string[] versions)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 }) _edits.Follow(target, name, served, versions);
    }

    private static string[] Asking(string attribute, string target = "typeof(EntryPoint).Assembly", string before = "", string after = Twice)
    {
        var asks = $"System.Attribute.IsDefined({target}, typeof({attribute}), false) ? 100 : 200";
        return [Source("value", before, asks), Source("value.Twice()", after, asks), Source("value", before, asks)];
    }

    private static string Source(string edited, string types = "", string asks = "0") => $$"""
        {{types}}
        public static class EntryPoint
        {
            private static int Edit(int value) => {{edited}};
            private static int Asks() => {{asks}};
            public static int Run(int value) => Edit(value) + Asks();
        }
        """;
}
