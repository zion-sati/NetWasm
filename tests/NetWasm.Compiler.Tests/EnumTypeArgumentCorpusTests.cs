// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Generic methods called with an enum of another assembly, whose reference names no underlying type.
public sealed class EnumTypeArgumentCorpusTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void AGenericMethodTakesALibrarysEnumForAValue(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("EnumTypeArgument.Library", LibrarySource);
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "EnumTypeArgument.Application",
            ApplicationSource,
            "EnumTypeArgument.Application.EntryPoint",
            optimize,
            target,
            0,
            ImmutableArray.Create(library)));

        Assert.Equal(0, result);
    }

    private const string LibrarySource = """
        namespace EnumTypeArgument.Library;

        public enum I1 : sbyte { Low = sbyte.MinValue, High = 3 }
        public enum U1 : byte { Low = 1, High = byte.MaxValue }
        public enum I2 : short { Low = short.MinValue, High = 3 }
        public enum U2 : ushort { Low = 1, High = ushort.MaxValue }
        public enum I4 : int { Low = int.MinValue, High = 3 }
        public enum U4 : uint { Low = 1, High = uint.MaxValue }
        public enum I8 : long { Low = long.MinValue, High = 3 }
        public enum U8 : ulong { Low = 1, High = ulong.MaxValue }
        """;

    private const string ApplicationSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using EnumTypeArgument.Library;

        namespace EnumTypeArgument.Application;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var failures = 0;
                failures += Direct();
                failures += Generic(I1.Low, I1.High) + Generic(U1.Low, U1.High);
                failures += Generic(I2.Low, I2.High) + Generic(U2.Low, U2.High);
                failures += Generic(I4.Low, I4.High) + Generic(U4.Low, U4.High);
                failures += Generic(I8.Low, I8.High) + Generic(U8.Low, U8.High);
                return failures;
            }

            // Calls that name the enum themselves.
            private static int Direct()
            {
                var failures = 0;
                if (new Lazy<DayOfWeek>(() => DayOfWeek.Friday).Value != DayOfWeek.Friday) failures++;
                if (Activator.CreateInstance<DayOfWeek>() != DayOfWeek.Sunday) failures++;
                if (Activator.CreateInstance<I8>() != 0) failures++;
                Span<byte> bytes = stackalloc byte[8];
                Unsafe.WriteUnaligned(ref bytes[0], I1.Low);
                if (Unsafe.ReadUnaligned<I1>(ref bytes[0]) != I1.Low || (int)Unsafe.ReadUnaligned<I1>(ref bytes[0]) != -128) failures++;
                Unsafe.WriteUnaligned(ref bytes[0], I2.Low);
                if ((int)Unsafe.ReadUnaligned<I2>(ref bytes[0]) != -32768) failures++;
                Unsafe.WriteUnaligned(ref bytes[0], U4.High);
                if ((long)Unsafe.ReadUnaligned<U4>(ref bytes[0]) != 4294967295) failures++;
                MemoryMarshal.Write(bytes, I8.Low);
                if (MemoryMarshal.Read<I8>(bytes) != I8.Low) failures++;
                if (Unsafe.BitCast<I1, byte>(I1.Low) != 128) failures++;
                if (Unsafe.BitCast<ushort, U2>(ushort.MaxValue) != U2.High) failures++;
                if (Unsafe.BitCast<long, U8>(-1) != U8.High) failures++;
                return failures;
            }

            // Calls that name a type parameter.
            private static int Generic<T>(T low, T high) where T : unmanaged, Enum
            {
                var failures = 0;
                var lazy = new Lazy<T>(() => high);
                if (!lazy.Value.Equals(high)) failures++;
                if (!Activator.CreateInstance<T>().Equals(default(T))) failures++;
                Span<byte> bytes = stackalloc byte[8];
                MemoryMarshal.Write(bytes, low);
                if (!MemoryMarshal.Read<T>(bytes).Equals(low)) failures++;
                Unsafe.WriteUnaligned(ref bytes[0], high);
                if (!Unsafe.ReadUnaligned<T>(ref bytes[0]).Equals(high)) failures++;
                if (!Unsafe.BitCast<T, T>(low).Equals(low)) failures++;
                var values = MemoryMarshal.Cast<byte, T>(bytes);
                values[0] = low;
                if (!Unsafe.As<byte, T>(ref bytes[0]).Equals(low)) failures++;
                return failures;
            }
        }
        """;
}
