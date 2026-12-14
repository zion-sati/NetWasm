// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A static method of a type that is not beforefieldinit stayed a call, as one that triggers the type's initialization,
// even where the type declares no initializer to run: Roslyn's <PrivateImplementationDetails>, whose helpers index every
// inline array (BigInteger's blocks in Dragon4, which "F2" formatting runs). They inline now. A type with a static
// constructor still runs it before its method's body, which stays a call.
public sealed class TypeWithoutInitializerInliningCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        [InlineArray(8)]
        public struct Eight
        {
            private int _element;
        }

        public static class Log
        {
            public static int Value;
        }

        // No static constructor, so beforefieldinit: it inlined before too, and stays the control.
        public static class Plain
        {
            public static int Twice(int value) => value * 2;
        }

        // An explicit static constructor: strict initialization, which must run before Twice's body.
        public static class Strict
        {
            static Strict()
            {
                Log.Value = Log.Value * 10 + 1;
            }

            public static int Twice(int value)
            {
                Log.Value = Log.Value * 10 + 2;
                return value * 2;
            }
        }

        public static class Walks
        {
            // Indexing an inline array goes through Roslyn's <PrivateImplementationDetails> helpers.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Sum(int scale)
            {
                var values = new Eight();
                for (var index = 0; index < 8; index++)
                {
                    values[index] = index * scale + 1;
                }
                var sum = 0;
                foreach (var value in values)
                {
                    sum = sum * 3 + value;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Calls(int input)
            {
                Log.Value = 5;
                var plain = Plain.Twice(input);
                var strict = Strict.Twice(input) + Strict.Twice(input + 1);
                return Log.Value * 1000 + plain * 10 + strict;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input < 10 ? Walks.Sum(input) : Walks.Calls(input);
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void StaticMethodsOfTypesWithoutAnInitializerInlineAndAStaticConstructorStillRunsFirst(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("TypeWithoutInitializerInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset == FinalWasmOptimization.O3)
        {
            Assert.DoesNotMatch(@"call \$[^\n]*<PrivateImplementationDetails>", Function(assets, result, "Walks::Sum"));
            var calls = Function(assets, result, "Walks::Calls");
            Assert.DoesNotMatch(@"call \$Plain::Twice", calls);
            Assert.Matches(@"call \$Strict::Twice", calls);
        }

        // As desktop .NET computes them, each input in a fresh process: inline array sums, and the static constructor's
        // mark (1) between the caller's 5 and the first call's 2.
        foreach (var (input, expected) in new[] { (0, 3280), (1, 4916), (7, 14732), (10, 5122242), (23, 5122554) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private const string StrictSource = """
        using System;
        using System.Runtime.CompilerServices;

        public struct Pair
        {
            public int A;
            public int B;

            public Pair(int a, int b)
            {
                A = a;
                B = b;
            }

            public int Sum => A + B;
        }

        public sealed class Box
        {
            public int Value;

            public Box(int value)
            {
                Value = value;
            }
        }

        public static class Helper
        {
            public static int Twice(int value) => value * 2;
        }

        public static class Walks
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Accessor(int input)
            {
                var pair = new Pair(input, 3);
                return pair.Sum * 10;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Allocations(int input)
            {
                _ = new Box(input);
                return new Box(input + 1).Value * 2;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Static(int input) => Helper.Twice(input) + 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Delegate(Func<int, int> twice, int input) => twice(input);
        }

        public static class EntryPoint
        {
            public static int Run(int input) =>
                Walks.Accessor(input) + Walks.Allocations(input) * 1000 + Walks.Static(input) * 100000 +
                Walks.Delegate(Helper.Twice, input) * 10000000;
        }
        """;

    // Every user of the trigger classifier gets the precise answer. C# marks a type without a static constructor
    // beforefieldinit, so the fixture clears the flag: Pair, Box and Helper are then strict types with no initializer,
    // as another compiler may emit them. With no initializer to run, they compile as the same types left beforefieldinit
    // do: at O3 the module comes out the same, accessor, allocations, static call and delegate dispatch included, and
    // the static method inlines.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void StrictTypesWithoutAnInitializerCompileAsBeforeFieldInitTypesDo(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var control = assets.CompileOptimizedSource("StrictTypesWithoutInitializer", StrictSource);
        var strictDirectory = Directory.CreateDirectory(Path.Combine(assets.Directory, "strict")).FullName;
        var assembly = Path.Combine(strictDirectory, Path.GetFileName(control));
        File.Copy(control, assembly);
        ClearBeforeFieldInit(assembly, "Pair", "Box", "Helper");
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset == FinalWasmOptimization.O3)
        {
            var expected = NetWasmCompiler.Compile(new CompilerOptions(control, [assets.CoreLib], "EntryPoint", "Run",
                [], Target: target, Optimization: preset));
            Assert.Equal(Print(assets, expected), Print(assets, result));
            Assert.DoesNotMatch(@"call \$Helper::", Function(assets, result, "Walks::Static"));
        }

        foreach (var (input, value) in new[] { (0, 102030), (1, 20304040), (5, 101112080) })
        {
            Assert.Equal(value,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    // Clears beforefieldinit on the named types, each of which must declare no static constructor.
    private static void ClearBeforeFieldInit(string assembly, params string[] names)
    {
        var image = File.ReadAllBytes(assembly);
        var cleared = new List<string>();
        using (var reader = new PEReader(new MemoryStream(image)))
        {
            var metadata = reader.GetMetadataReader();
            var table = reader.PEHeaders.MetadataStartOffset + metadata.GetTableMetadataOffset(TableIndex.TypeDef);
            var rowSize = metadata.GetTableRowSize(TableIndex.TypeDef);
            foreach (var handle in metadata.TypeDefinitions)
            {
                var type = metadata.GetTypeDefinition(handle);
                var name = metadata.GetString(type.Name);
                if (!names.Contains(name)) continue;
                Assert.DoesNotContain(type.GetMethods(),
                    method => metadata.GetString(metadata.GetMethodDefinition(method).Name) == ".cctor");
                Assert.True((type.Attributes & TypeAttributes.BeforeFieldInit) != 0, name);
                // The flags are a row's first column.
                var flags = image.AsSpan(table + (MetadataTokens.GetRowNumber(handle) - 1) * rowSize, sizeof(uint));
                BinaryPrimitives.WriteUInt32LittleEndian(flags,
                    BinaryPrimitives.ReadUInt32LittleEndian(flags) & ~(uint)TypeAttributes.BeforeFieldInit);
                cleared.Add(name);
            }
        }
        Assert.Equal(names.Order(), cleared.Order());
        File.WriteAllBytes(assembly, image);
    }

    private static string Function(TestAssets assets, CompilationResult result, string name)
    {
        var function = Regex.Match(Print(assets, result),
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }
}
