// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Every caller of IFormattable.ToString calls one method of CoreLib in a build that takes edits, so an edit of an enum has that method written
// again and leaves the callers as they are. What a caller gets and what it catches is what desktop .NET gives it.
public sealed class HotReloadFormattedTextTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadFormattedTexts");

    // The callers are there before the edit. The first edit has the program's own enum, a number and types of its own answer; the later ones an
    // enum that is new, and one that has a new member.
    [Theory]
    [InlineData("Direct", "last, last, last")]
    [InlineData("Constrained", "last, last, last")]
    [InlineData("Composed", "last, last, last")]
    [InlineData("Trace", "last, last, last")]
    // Only a whole compile gives the code that runs a member for an expression tree another type (HotReloadTreeMemberTests).
    [InlineData("Compiled", "last, whole, last")]
    public void EveryObjectAnswersAsOnDesktop(string caller, string served)
    {
        string[] versions =
        [
            Source(caller, "None, Green", "", "0", ""),
            Source(caller, "None, Green", "", $"Told({caller})", ""),
            Source(caller, "None, Green", "[Flags] public enum Added : byte { None = 0, One = 1, Two = 2 }", $"Told({caller})", "Added.One | Added.Two, (Added?)Added.One, (Added)8"),
            Source(caller, "None, Green, Orange", "[Flags] public enum Added : byte { None = 0, One = 1, Two = 2 }", $"Told({caller})", "Added.One | Added.Two, (Added?)Added.One, (Added)8, Known.Orange"),
        ];
        var expected = versions.Select(static version => DesktopEntryPoint.Run(version, 3)).ToArray();

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            Assert.Equal(expected, _edits.Follow(target, caller, served, versions));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyABuildThatTakesEditsHasTheSharedMethod(bool takesEdits)
    {
        using var assets = TestAssets.Create();
        var source = Source("Direct", "None, Green", "", "Told(Direct)", "");

        var program = NetWasmCompiler.Compile(new(assets.CompileSourceWithPortablePdb("HotReloadFormattedTexts", source), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O0,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = takesEdits ? ["HotReloadFormattedTexts"] : [] }).Program;

        Assert.Equal(takesEdits, program.SharedObjectDispatch.Values.Any(static body => body.Definition.Name == "DispatchFormattedToString"));
    }

    private const string Tree = """
        private static readonly Expression<Func<IFormattable?, string?, IFormatProvider?, string>> Tree = (item, format, provider) => item!.ToString(format, provider);
        private static string? Compiled(object? item, string? format, IFormatProvider? provider) => Tree.Compile()((IFormattable?)item, format, provider);
        """;

    private static string Source(string caller, string members, string added, string edit, string items) => $$"""
        using System;
        using System.Globalization;
        using System.Linq.Expressions;

        public enum Known { {{members}} }
        {{added}}
        public sealed class Tagged : IFormattable
        {
            public string ToString(string? format, IFormatProvider? provider) => (format ?? "none") + (provider is NumberFormatInfo numbers ? numbers.NumberDecimalSeparator : "none");
            public override string ToString() => "plain";
        }
        public struct Refusing : IFormattable
        {
            public string ToString(string? format, IFormatProvider? provider) => throw new NotSupportedException(format);
        }
        public static class EntryPoint
        {
            private static readonly NumberFormatInfo Comma = new() { NumberDecimalSeparator = "," };
            private static string? Direct(object? item, string? format, IFormatProvider? provider) => ((IFormattable?)item)!.ToString(format, provider);
            private static string? Constrained(object? item, string? format, IFormatProvider? provider) => item is Known known ? Text(known, format, provider) : Text((IFormattable)item!, format, provider);
            private static string Text<T>(T item, string? format, IFormatProvider? provider) where T : IFormattable => item.ToString(format, provider);
            private static string? Composed(object? item, string? format, IFormatProvider? provider) => string.Format(provider, "{0:" + format + "}", item);
            {{(caller == "Compiled" ? Tree : "")}}
            private static string? Trace(object? item, string? format, IFormatProvider? provider)
            {
                try { return Direct(item, format, provider); }
                catch (NotSupportedException error) { return error.StackTrace!.Contains("Dispatch") + error.Message; }
            }
            private static int Told(Func<object?, string?, IFormatProvider?, string?> asked)
            {
                object?[] items = [Known.Green, (Known)7, (Known?)Known.Green, (Known?)null, null, 12, 1.5, 2.25m, new Tagged(), new Refusing(), {{items}}];
                var answers = 17;
                foreach (var item in items)
                {
                    foreach (var format in new[] { null, "", "G", "D", "F", "Q" })
                    {
                        string? text;
                        try { text = asked(item, format, format == "" ? null : Comma); }
                        catch (Exception error) { text = error.GetType().Name + error.InnerException?.GetType().Name; }
                        foreach (var letter in text ?? "nothing") answers = unchecked(answers * 31 + letter);
                    }
                }
                return answers;
            }
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value) + (value > 1000 ? Told(Direct) + Told(Constrained) + Told(Composed) + Told(Trace) + Told({{caller}}) : 0);
        }
        """;
}
