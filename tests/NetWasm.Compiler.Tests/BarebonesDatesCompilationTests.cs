// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// TimeSpan, DateTime, DateTimeOffset, DateOnly and TimeOnly of a barebones program, whose values are CoreLib's code.
public sealed class BarebonesDatesCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void DatesReturnWhatTheyReturnOnDesktop(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var source = "#nullable enable annotations\n" +
            File.ReadAllText(Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "BarebonesDates.cs")) + """

            internal static partial class BarebonesDates
            {
                private static bool ParseConstant(ReadOnlySpan<char> text, out TimeSpan value) => TimeSpan.TryParse(text, out value);
            }

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => BarebonesDates.Run(input, null);
            }
            """;
        var inputs = Enumerable.Range(0, 4096).ToArray();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesDates", source, library), [library], optimization, target);

        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var expected = inputs.Select(static input => $"{input}: {BarebonesDates.Run(input, CultureInfo.InvariantCulture)}").ToArray();
        CultureInfo.CurrentCulture = culture;
        var run = BarebonesModule.Call(compiled, assets.Directory, [.. inputs.Select(static input => new object[] { "run", input })]);
        Assert.Equal(expected, inputs.Zip(run.Results, static (input, result) => $"{input}: {result}"));
        Assert.Empty(run.Imports);
    }

    // What .NET 11 reads. The end of a day is the start of the next one, and for a TimeOnly the start of the day.
    [Theory]
    [InlineData("24:00", "2020-02-29 00:00:00", 0)]
    [InlineData("24:00:00.0", "2020-02-29 00:00:00", 0)]
    [InlineData("23:59:59.99999999", "2020-02-29 00:00:00", 0)]
    [InlineData("23:59:59.9999999", "2020-02-28 23:59:59.9999999", 863_999_999_999)]
    [InlineData("24:00:01", null, -1)]
    [InlineData("24:01", null, -1)]
    [InlineData("25:00", null, -1)]
    public void TheEndOfTheDayIsAMidnight(string time, string? expected, long ticks)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesMidnight", $$"""
            using System;
            using System.Runtime.InteropServices;

            public static class Exports
            {
                [UnmanagedCallersOnly(EntryPoint = "date")]
                public static long ReadDate() => DateTime.TryParse("2020-02-28T{{time}}", out DateTime value) ? value.Ticks : -1;

                [UnmanagedCallersOnly(EntryPoint = "time")]
                public static long ReadTime() => TimeOnly.TryParse("{{time}}", out TimeOnly value) ? value.Ticks : -1;

                [UnmanagedCallersOnly(EntryPoint = "last")]
                public static long ReadLastDay() => DateTime.TryParse("9999-12-31T24:00", out DateTime value) ? value.Ticks : -1;
            }
            """, library), [library], FinalWasmOptimization.Oz);

        var date = expected is null ? -1 : DateTime.Parse(expected, CultureInfo.InvariantCulture).Ticks;
        Assert.Equal([$"{date}", $"{ticks}", "-1"], BarebonesModule.Call(compiled, assets.Directory, ["date"], ["time"], ["last"]).Results);
    }

    // The program takes the time from whatever clock it has: the lines of the guide.
    [Fact]
    public void AProgramReadsTheClockOfWasiPreview1()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesPreview1Clock", $$"""
            using System;
            using System.Runtime.InteropServices;

            public static unsafe class Program
            {
                [DllImport("wasi_snapshot_preview1", EntryPoint = "clock_time_get"), WasmImportLinkage]
                private static extern int ReadClock(int clock, long precision, long* nanoseconds);

                [UnmanagedCallersOnly(EntryPoint = "_start")]
                public static void Start()
                {
                    long nanoseconds;
                    ReadClock(0, 0, &nanoseconds);
                    DateTime now = DateTime.UnixEpoch.AddTicks(nanoseconds / 100);
                    {{RequireNow}}
                }
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal("", BarebonesModule.RunCommandInWasmtime(compiled, assets.Directory));
    }

    [Fact]
    public void AComponentReadsTheClockOfWasi()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesSystemClock", $$"""
            using System;
            using System.Runtime.InteropServices;

            public static unsafe class Program
            {
                private struct Instant { public long Seconds; public uint Nanoseconds; }

                [DllImport("wasi:clocks/system-clock@0.3.2", EntryPoint = "now"), WasmImportLinkage]
                private static extern void ReadClock(Instant* time);

                [UnmanagedCallersOnly(EntryPoint = "wasi:cli/run@0.3.2#run")]
                public static int Run()
                {
                    Instant time;
                    ReadClock(&time);
                    DateTime now = DateTime.UnixEpoch.AddTicks(time.Seconds * TimeSpan.TicksPerSecond + time.Nanoseconds / 100);
                    {{RequireNow}}
                    return 0;
                }
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal("", BarebonesModule.RunComponentInWasmtime(compiled, assets));
    }

    // The test's host returns 5 for a function without arguments.
    [Fact]
    public void AProgramReadsTheClockOfItsHost()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesHostClock", """
            using System;
            using System.Runtime.InteropServices;

            public static class Exports
            {
                [DllImport("env", EntryPoint = "now"), WasmImportLinkage]
                private static extern double Milliseconds();

                [UnmanagedCallersOnly(EntryPoint = "run")]
                public static long Run()
                {
                    DateTime now = DateTime.UnixEpoch.AddMilliseconds(Milliseconds());
                    return now.Ticks;
                }
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal([$"{DateTime.UnixEpoch.AddMilliseconds(5).Ticks}"], BarebonesModule.Call(compiled, assets.Directory, ["run"]).Results);
    }

    // There is no clock behind them, so C# says that they are not there.
    [Theory]
    [InlineData("DateTime", "UtcNow")]
    [InlineData("DateTime", "Now")]
    [InlineData("DateTime", "Today")]
    [InlineData("DateTimeOffset", "UtcNow")]
    [InlineData("DateTimeOffset", "Now")]
    public void ADateHasNoClock(string type, string member)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();

        var error = Assert.ThrowsAny<Exception>(() => assets.CompileSourceWithoutCoreLib("BarebonesNoClock",
            $$"""public static class Exports { public static long Run() => System.{{type}}.{{member}}.Ticks; }""", library));

        Assert.Contains($"'{type}' does not contain a definition for '{member}'", error.Message);
    }

    // Traps unless the program's clock and this process's are about the same.
    private static string RequireNow =>
        $"if ((now - new DateTime({DateTime.UtcNow.Ticks})).Duration() > TimeSpan.FromMinutes(10.0)) DateTime.Parse(default);";
}
