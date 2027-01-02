// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The decimal of a barebones program: CoreLib's arithmetic, with text and conversions of its own.
public sealed class BarebonesDecimalsCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void DecimalsReturnWhatTheyReturnOnDesktop(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var source = File.ReadAllText(Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "BarebonesDecimals.cs")) + """

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => BarebonesDecimals.Run(input);
            }
            """;
        var inputs = Enumerable.Range(0, 4096).Where(static input => (input & 7) != BarebonesDecimals.FloatingKind).ToArray();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesDecimals", source, library), [library], optimization,
            target);

        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var expected = inputs.Select(static input => $"{input}: {BarebonesDecimals.Run(input)}").ToArray();
        CultureInfo.CurrentCulture = culture;
        var run = BarebonesModule.Call(compiled, assets.Directory, [.. inputs.Select(static input => new object[] { "run", input })]);
        Assert.Equal(expected, inputs.Zip(run.Results, static (input, result) => $"{input}: {result}"));
        Assert.Empty(run.Imports);
    }

    // What .NET 11 makes of them: the nearest decimal, with up to 28 places.
    [Theory]
    [InlineData("0.1", "0.1000000000000000055511151231")]
    [InlineData("1.0 / 3", "0.3333333333333333148296162562")]
    [InlineData("1e28", "9999999999999999583119736832")]
    [InlineData("79228162514264333195497439231.0", "79228162514264328797450928128")]
    [InlineData("123456789.123", "123456789.12299999594688415527")]
    [InlineData("7.000000000000001E-05", "0.0000700000000000000074202797")]
    [InlineData("2.5", "2.5")]
    [InlineData("6e-29", "0.0000000000000000000000000001")]
    [InlineData("4e-29", "0")]
    [InlineData("-0.0", "0")]
    [InlineData("-1e-40", "0")]
    [InlineData("0.1f", "0.100000001490116119384765625")]
    [InlineData("1e-10f", "0.0000000001000000013351431960")]
    [InlineData("7.9228157e28f", "79228157791897854723898736640")]
    public void AFloatingPointNumberBecomesTheNearestDecimal(string number, string expected)
    {
        var type = number.EndsWith('f') ? "float" : "double";

        Assert.Equal("1", RunOnce($$"""
            private static decimal Convert({{type}} value) => (decimal)value;
            private static bool Check()
            {
                Span<char> text = stackalloc char[40];
                Convert({{number}}).TryFormat(text, out int length);
                return text[..length].SequenceEqual("{{expected}}");
            }
            """));
    }

    // The nearest number, and the even one in the middle.
    [Theory]
    [InlineData("double", "0.1m", "0.1")]
    [InlineData("double", "decimal.MaxValue", "79228162514264337593543950336.0")]
    [InlineData("double", "9007199254740993m", "9007199254740992.0")]
    [InlineData("double", "9007199254740993.000000000001m", "9007199254740994.0")]
    [InlineData("double", "0.0000000000000000000000000001m", "1e-28")]
    [InlineData("double", "1.00m", "1.0")]
    [InlineData("float", "16777217m", "16777216f")]
    [InlineData("float", "16777217.000001m", "16777218f")]
    [InlineData("float", "-0.3333333333333333333333333333m", "-0.33333334f")]
    public void ADecimalBecomesTheNearestFloatingPointNumber(string type, string number, string expected) =>
        Assert.Equal("1", RunOnce($$"""
            private static {{type}} Convert(decimal value) => ({{type}})value;
            private static bool Check() => Convert({{number}}) == {{expected}};
            """));

    [Theory]
    [InlineData("decimal.MaxValue", "left + 1m")]
    [InlineData("decimal.MaxValue", "left * 2m")]
    [InlineData("decimal.MinValue", "left - 1m")]
    [InlineData("1m", "left / (left - 1m)")]
    [InlineData("1m", "left % (left - 1m)")]
    [InlineData("2147483648m", "(int)left")]
    [InlineData("-1m", "(ulong)left")]
    [InlineData("256m", "(byte)left")]
    [InlineData("-129m", "(sbyte)left")]
    [InlineData("32768m", "(short)left")]
    [InlineData("65536m", "(char)left")]
    [InlineData("922337203685478m", "decimal.ToOACurrency(left)")]
    [InlineData("1m", "(decimal)((double)left * 1e29)")]
    [InlineData("1m", "(decimal)((double)left * double.NaN)")]
    [InlineData("1m", "(decimal)((float)left * float.NegativeInfinity)")]
    [InlineData("1m", "Math.Round(left, 29)")]
    [InlineData("1m", "Math.Round(left, (MidpointRounding)5)")]
    [InlineData("1m", "new decimal(0, 0, 0, false, 29)")]
    [InlineData("1m", "decimal.Parse(\"1.2.3\")")]
    [InlineData("1m", "decimal.Parse(\"79228162514264337593543950336\")")]
    [InlineData("1m", "decimal.Parse(\"1\", NumberStyles.Currency)")]
    [InlineData("1m", "left.TryFormat(stackalloc char[40], out _, \"N2\")")]
    [InlineData("1m", "left.TryFormat(stackalloc char[40], out _, \"R\")")]
    public void WhatADecimalCannotHoldTraps(string value, string expression) =>
        Assert.Equal("trap", RunOnce($$"""
            private static bool Check()
            {
                decimal left = Value({{value}});
                var result = {{expression}};
                return !result.Equals(default);
            }
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static decimal Value(decimal value) => value;
            """));

    [Fact]
    public void ABillIsReadCalculatedAndWritten() =>
        Assert.Equal("1", RunOnce("""
            private static int Total(ReadOnlySpan<byte> price, int count, Span<byte> destination)
            {
                if (!decimal.TryParse(price, out decimal each)) return 0;
                decimal total = Math.Round(each * count * 1.175m, 2, MidpointRounding.AwayFromZero);
                return total.TryFormat(destination, out int length) ? length : 0;
            }
            private static bool Check()
            {
                Span<byte> text = stackalloc byte[40];
                return text[..Total("19.90"u8, 3, text)].SequenceEqual("70.15"u8) && Total("19,90.1.0"u8, 3, text) == 0;
            }
            """));

    private static string RunOnce(string members)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesDecimal", $$"""
            using System;
            using System.Globalization;
            using System.Runtime.InteropServices;

            public static class Exports
            {
                [UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run() => Check() ? 1 : 0;

                {{members}}
            }
            """, library), [library], FinalWasmOptimization.Oz);
        return Assert.Single(BarebonesModule.Call(compiled, assets.Directory, ["run"]).Results);
    }
}
