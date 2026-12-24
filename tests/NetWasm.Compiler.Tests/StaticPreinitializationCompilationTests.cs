// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A type whose static constructor only stores constants in its own static fields starts with those values in the
// static data at O1 and above, as Native AOT preinitializes it: nothing runs the constructor and nothing checks that
// it ran, so the loop over Counters.Inner (shaped like LowLevelPerf's StaticIntPlus) and the reads of every width
// carry no initialization check. Each width reads back as .NET reads it, a literal is the same object as its ldstr, a
// precise type's last store wins, and a later write persists. A native int initializer and a generic type keep their
// initializers. O0 keeps every initializer and check, with the same results.
public sealed partial class StaticPreinitializationCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public enum Mode : short { Off = 0, On = 7, Max = 300 }

        // Field initializers that only store constants: beforefieldinit, preinitialized.
        public static class Counters
        {
            public static int Inner = 100000;
            public static bool Flag = true;
            public static byte Small = unchecked((byte)300);
            public static sbyte Negative = -5;
            public static char Letter = 'Q';
            public static short Short = -1234;
            public static ushort Unsigned = 65000;
            public static uint Mask = 0xF0F0F0F0;
            public static long Large = long.MinValue + 3;
            public static ulong Unsigned64 = 4000000000;
            public static float Half = 0.5f;
            public static float NegativeZero = -0.0f;
            public static double Third = 1.0 / 3.0;
            public static double NotANumber = double.NaN;
            public static Mode Current = Mode.Max;
            public static string Name = "Hello";
            public static object Boxed = "Boxed";
            public static int Unread = 77;
        }

        // An explicit static constructor that only stores constants: precise, preinitialized; the last store wins.
        public static class Precise
        {
            public static int Value;
            public static string Text;

            static Precise()
            {
                Value = 1;
                Text = "first";
                Value = 42;
            }
        }

        // A native int initializer converts its constant, which runs code: the type keeps its initializer.
        public static class Native
        {
            public static nint Pointer = 5;
        }

        // Each instantiation of a generic type has statics of its own: it keeps its initializer.
        public static class Generic<T>
        {
            public static int Size = 16;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Loop(int input)
            {
                long sum = 0;
                for (var i = 0; i < Counters.Inner / 1000 + input; i++) sum += i;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Read()
            {
                long sum = Counters.Flag ? 1 : 0;
                sum += Counters.Small + Counters.Negative + Counters.Letter + Counters.Short + Counters.Unsigned;
                sum = sum * 3 + Counters.Mask + (Counters.Large >> 60) + (long)(Counters.Unsigned64 >> 3);
                sum += (long)(Counters.Half * 4) + (1 / Counters.NegativeZero < 0 ? 5 : 7) + (long)(Counters.Third * 300);
                sum += (double.IsNaN(Counters.NotANumber) ? 11 : 13) + (short)Counters.Current;
                sum += Counters.Name.Length * 17 + (ReferenceEquals(Counters.Name, "Hello") ? 19 : 23);
                sum += Counters.Boxed is string boxed && ReferenceEquals(boxed, "Boxed") ? 29 : 31;
                return sum;
            }

            public static int Run(int input)
            {
                var sum = Loop(input) + Read();
                Counters.Inner += input;
                sum += Counters.Inner * 3;
                sum += Precise.Value * 37 + Precise.Text.Length;
                sum += Native.Pointer * 41;
                sum += Generic<int>.Size + Generic<string>.Size * 2;
                return unchecked((int)(sum ^ (sum >> 32)));
            }
        }
        """;

    // As .NET 10 computes them, each in a new process.
    public static TheoryData<int, int> Cases => new()
    {
        { 0, 247853831 },
        { 1, 247853932 },
        { 2, 247854036 },
        { 5, 247854354 },
        { 13, 247855246 },
        { 40, 247858731 },
    };

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void ConstantInitializersBecomeStaticData(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StaticPreinitialization_{target}_{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        var printed = Print(assets, result);
        var preinitialized = optimization != FinalWasmOptimization.O0;
        Assert.Equal(!preinitialized, Initializes(printed, "Loop"));
        Assert.Equal(!preinitialized, Initializes(printed, "Read"));
        var initializers = Initializers(printed);
        Assert.Equal(!preinitialized, initializers.Any(name => name.EndsWith(InitializerKey(assembly, "Counters"), StringComparison.Ordinal)));
        Assert.Equal(!preinitialized, initializers.Any(name => name.EndsWith(InitializerKey(assembly, "Precise"), StringComparison.Ordinal)));
        Assert.Contains(initializers, name => name.EndsWith(InitializerKey(assembly, "Native"), StringComparison.Ordinal));
        Assert.Contains(initializers, static name => name.Contains("]Generic`1<primitive:i4>::", StringComparison.Ordinal));
        foreach (var (input, expected) in Cases.Select(row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // NetWasmManagedStaticPreinitialization: Enabled preinitializes at O0, where Auto keeps the constructor for the early
    // cutoff, and Disabled keeps every constructor and its checks above O0. The values are .NET's either way.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0, ManagedStaticPreinitialization.Enabled)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedStaticPreinitialization.Disabled)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz, ManagedStaticPreinitialization.Disabled)]
    public void TheOverrideTurnsPreinitializationOnAndOff(
        WasmTarget target, FinalWasmOptimization optimization, ManagedStaticPreinitialization preinitialization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StaticPreinitializationOverride_{target}_{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization,
            OptimizationOverrides: new(StaticPreinitialization: preinitialization)));

        var printed = Print(assets, result);
        var preinitialized = preinitialization == ManagedStaticPreinitialization.Enabled;
        Assert.Equal(!preinitialized, Initializes(printed, "Loop"));
        Assert.Equal(!preinitialized, Initializes(printed, "Read"));
        var initializers = Initializers(printed);
        Assert.Equal(!preinitialized, initializers.Any(name => name.EndsWith(InitializerKey(assembly, "Counters"), StringComparison.Ordinal)));
        Assert.Equal(!preinitialized, initializers.Any(name => name.EndsWith(InitializerKey(assembly, "Precise"), StringComparison.Ordinal)));
        foreach (var (input, expected) in Cases.Select(row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private const string StartupSource = """
        using System;
        using System.Runtime.CompilerServices;

        // A module initializer runs at startup by its own call, whatever its declaring type's static constructor stores.
        public static class Setup
        {
            public static int Seed = 3;
            public static int Started;

            [ModuleInitializer]
            internal static void Start()
            {
                Started = 40;
                Later.Value = 9;
            }
        }

        // Starts with 1; the module initializer's write persists.
        public static class Later
        {
            public static int Value = 1;
        }

        // A precise type whose constructor only stores constants.
        public static class Explicit
        {
            public static int Value;

            static Explicit()
            {
                Value = 5;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Explicit.Value += input;
                RuntimeHelpers.RunClassConstructor(typeof(Explicit).TypeHandle);
                RuntimeHelpers.RunClassConstructor(typeof(Later).TypeHandle);
                return Setup.Seed * 1000000 + Setup.Started * 10000 + Later.Value * 100 + Explicit.Value;
            }
        }
        """;

    // A module initializer is never preinitialized, even where its declaring type's own constructor is: it still runs at
    // startup and its writes persist over the starting values. RunClassConstructor of a preinitialized type runs
    // nothing, so a value written before it stays. As .NET 10 computes them: 3,400,905 plus the input.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void ModuleInitializersAndRunClassConstructorKeepDesktopValues(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StaticPreinitializationStartup_{target}_{optimization}", StartupSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        var initializers = Initializers(Print(assets, result));
        var preinitialized = optimization != FinalWasmOptimization.O0;
        foreach (var type in new[] { "Setup", "Later", "Explicit" })
            Assert.Equal(!preinitialized, initializers.Any(name => name.EndsWith(InitializerKey(assembly, type), StringComparison.Ordinal)));
        foreach (var input in new[] { 0, 1, 2, 7, 40 })
        {
            Assert.Equal(3400905 + input, ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    // Whether the EntryPoint method runs a static initialization check.
    private static bool Initializes(string printed, string name) =>
        Initialization().IsMatch(FunctionHeader().Split(printed).Skip(1)
            .Single(function => function.StartsWith("$EntryPoint::" + name + " ", StringComparison.Ordinal)));

    // The names of the functions that run a type initializer once, each named after its initializer's metadata key.
    private static string[] Initializers(string printed) =>
        [.. InitializerFunction().Matches(printed).Select(static match => match.Groups[1].Value)];

    // How an initializer function's name ends for a non-generic type's static constructor: its method token.
    private static string InitializerKey(string assembly, string type)
    {
        using var stream = File.OpenRead(assembly);
        using var image = new PEReader(stream);
        var reader = image.GetMetadataReader();
        var definition = reader.TypeDefinitions.Select(reader.GetTypeDefinition)
            .Single(candidate => reader.GetString(candidate.Name) == type);
        var constructor = definition.GetMethods()
            .Single(method => reader.GetString(reader.GetMethodDefinition(method).Name) == ".cctor");
        return $":0x{MetadataTokens.GetToken(constructor):x8}>";
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*static\.initialize")]
    private static partial Regex Initialization();

    [GeneratedRegex(@"\(func \$""?(static\.initialize<.*?>)""? \(;")]
    private static partial Regex InitializerFunction();
}
