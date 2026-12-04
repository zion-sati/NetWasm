// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An object hole with no item format calls each receiver's TryFormat (or IFormattable.ToString) with an empty format
// through dispatch. Where every call that reaches a number type's formatting passes it no format, the constant argument
// reduction answers the format's Length and IsNullOrEmpty reads, so the program keeps the default format's code and none
// of the parser of item formats (ArgumentOutOfRangeException's actual value is formatted so in most programs). A program
// that also formats with an item format keeps the parser, and either way writes desktop's text.
public sealed class EmptyFormatDispatchCompilationTests
{
    [Theory]
    [InlineData("string.Format(\"v={0}|{1}\", Box(input), Box(-input))", false, "v=41|-41")]
    [InlineData("string.Format(\"v={0}|{1}\", Box(input), Box(-input)) + input.ToString(\"X4\")", true, "v=41|-410029")]
    public void AnObjectHoleOfBoxedIntegersReachesNoFormatParser(string expression, bool parser, string expected)
    {
        using var assets = TestAssets.Create();
        var source = $$"""
            public static class EntryPoint
            {
                // An object-typed argument, not a box at the call: the hole formats an object.
                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static object Box(int value) => value;

                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                private static string Text(int input) => {{expression}};

                public static int Run(int input) => Text(input) == "{{expected}}" ? 42 : 1;
            }
            """;
        var assembly = assets.CompileOptimizedSource("EmptyFormatDispatch", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz));
        var reached = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName + "::" + body.Method.Definition.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(parser, reached.Contains("System.Number::ParseFormatSpecifier") || reached.Contains("System.Number::FindSection"));
        Assert.Equal(42, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 41));
    }
}
