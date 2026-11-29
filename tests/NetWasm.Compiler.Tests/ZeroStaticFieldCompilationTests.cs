// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A static readonly field every store of which stores the zero it starts as may read as that zero: stores of 0, +0.0f,
// +0.0, null and a platform check that is never true on NetWasm count, a -0.0 does not, and a type initializer whose
// stores a filtered handler or a call that takes nothing sits among keeps each field as desktop reads it.
public sealed class ZeroStaticFieldCompilationTests
{
    private const string Source = """
        using System;

        public static class Settings
        {
            public static readonly int Count;
            public static readonly long Wide;
            public static readonly float Single;
            public static readonly double Real;
            public static readonly double Negative;
            public static readonly string? Name;
            public static readonly bool Windows;
            public static readonly int Switched;
            public static readonly int Filtered;
            public static readonly string Line;

            static Settings()
            {
                Count = 0;
                Wide = 0L;
                Single = 0f;
                Real = 0.0;
                Negative = -0.0;
                Name = null;
                Windows = OperatingSystem.IsWindows();
                // A call that takes nothing but is no platform check stores what it returns.
                Line = Environment.NewLine;
                switch (Name?.Length ?? 3)
                {
                    case 0: Switched = 0; break;
                    case 1: Switched = 0; break;
                    default: Switched = 0; break;
                }
                try
                {
                    Filtered = int.Parse("x");
                }
                catch (FormatException error) when (error.Message.Length > 0)
                {
                    Filtered = 0;
                }
            }
        }

        // A generic owner's initializer stores defaults into its own statics; another's stores into a neighbor's.
        public static class Cache<T>
        {
            public static object? Value = null;
            public static int Count = 0;
        }

        public static class Neighbor
        {
            public static int Shared;
        }

        public static class Writer
        {
            public static int Count;

            static Writer()
            {
                Neighbor.Shared = 0;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => (Cache<int>.Value is null ? 0 : 1) + Cache<long>.Count + Writer.Count + Neighbor.Shared +
                Settings.Count + (int)Settings.Wide + (int)Settings.Single + (int)Settings.Real +
                (double.IsNegative(Settings.Negative) ? 100 : 0) + (Settings.Name is null ? 10 : 0) +
                (Settings.Windows ? 1000 : 0) + Settings.Switched + Settings.Filtered + Settings.Line.Length * 10000 + input;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ZeroStoresReadAsDesktopReadsThem(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ZeroStaticFields_{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        Assert.Equal(10000 + 110 + 4, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // A type initializer that only stores zeros into its own statics changes nothing, so the type needs no check that it
    // ran; one that also stores into another type's static is an ordinary initializer and runs. IL may write a long's
    // zero as `ldc.i8 0`. Both read as desktop reads them.
    [Fact]
    public void ATypeInitializerOfOnlyDefaultsChangesNothingAndOneThatStoresElsewhereRuns()
    {
        using var assets = TestAssets.Create();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("DefaultInitializers"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("DefaultInitializers.dll");
        var other = module.DefineType("DefaultInitializers.Other", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var shared = other.DefineField("Shared", typeof(int), FieldAttributes.Public | FieldAttributes.Static);
        TypeBuilder Counter(string name, bool storesElsewhere, out FieldBuilder count)
        {
            var type = module.DefineType($"DefaultInitializers.{name}", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
            count = type.DefineField("Count", typeof(long), FieldAttributes.Public | FieldAttributes.Static);
            var initializer = type.DefineTypeInitializer().GetILGenerator();
            initializer.Emit(OpCodes.Ldc_I8, 0L);
            initializer.Emit(OpCodes.Stsfld, count);
            if (storesElsewhere)
            {
                initializer.Emit(OpCodes.Ldc_I4_0);
                initializer.Emit(OpCodes.Stsfld, shared);
            }
            initializer.Emit(OpCodes.Ret);
            return type;
        }
        var defaults = Counter("Defaults", false, out var defaultCount);
        var elsewhere = Counter("Elsewhere", true, out var elsewhereCount);
        var entry = module.DefineType("DefaultInitializers.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]).GetILGenerator();
        run.Emit(OpCodes.Ldsfld, defaultCount);
        run.Emit(OpCodes.Ldsfld, elsewhereCount);
        run.Emit(OpCodes.Add);
        run.Emit(OpCodes.Conv_I4);
        run.Emit(OpCodes.Ldsfld, shared);
        run.Emit(OpCodes.Add);
        run.Emit(OpCodes.Ldarg_0);
        run.Emit(OpCodes.Add);
        run.Emit(OpCodes.Ret);
        other.CreateType();
        defaults.CreateType();
        elsewhere.CreateType();
        entry.CreateType();
        var path = Path.Combine(assets.Directory, "DefaultInitializers.dll");
        assembly.Save(path);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "DefaultInitializers.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

        Assert.Equal(5, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // IL may store a long's zero as `ldc.i8 0` (C# writes `ldc.i4.0; conv.i8`): a field so stored reads as zero.
    [Fact]
    public void ALongZeroStoredAsAnEightByteConstantReadsAsZero()
    {
        using var assets = TestAssets.Create();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("ZeroLongField"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("ZeroLongField.dll");
        var settings = module.DefineType("ZeroLongField.Settings", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var wide = settings.DefineField("Wide", typeof(long), FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.InitOnly);
        var initializer = settings.DefineTypeInitializer().GetILGenerator();
        initializer.Emit(OpCodes.Ldc_I8, 0L);
        initializer.Emit(OpCodes.Stsfld, wide);
        initializer.Emit(OpCodes.Ret);
        var entry = module.DefineType("ZeroLongField.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]).GetILGenerator();
        run.Emit(OpCodes.Ldsfld, wide);
        run.Emit(OpCodes.Conv_I4);
        run.Emit(OpCodes.Ldarg_0);
        run.Emit(OpCodes.Add);
        run.Emit(OpCodes.Ret);
        settings.CreateType();
        entry.CreateType();
        var path = Path.Combine(assets.Directory, "ZeroLongField.dll");
        assembly.Save(path);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "ZeroLongField.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

        Assert.Equal(7, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }
}
