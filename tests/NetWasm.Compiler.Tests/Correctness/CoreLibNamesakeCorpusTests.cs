// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A program may declare its own type with the name of a CoreLib type: polyfill packages for older frameworks declare
// System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray, which C# calls for an array range. The program's type is
// its own, and the compiler's own uses of CoreLib's types (a struct's ToString, Equals and GetHashCode, an enum's
// name, an exception's fields) still mean CoreLib's. A polyfill method named like one of CoreLib's intrinsics
// (IsKnownConstant) runs as written. Only names no compiler rule matches bare may have namesakes
// (TypeNamesakeResolver); a program's own core type stops the build (CoreTypeNamesakeCompilationTests). The corpus
// builds without type names, so a struct's ToString is observed by running, not by its text. Against desktop .NET 11
// at every level, each case runs the program's namesakes beside the CoreLib types of the same names.
public sealed class CoreLibNamesakeCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AProgramsNamesakesOfCoreLibTypesStayItsOwn(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "CoreLibNamesakeCorpus",
            "NetWasm.Correctness.CoreLibNamesakes",
            Source,
            [.. Enumerable.Range(0, 4)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #pragma warning disable CS0436
        using System.Runtime.CompilerServices;

        namespace System.Runtime.CompilerServices
        {
            internal static class RuntimeHelpers
            {
                public static int Calls;

                public static T[] GetSubArray<T>(T[] array, global::System.Range range)
                {
                    Calls++;
                    var (offset, length) = range.GetOffsetAndLength(array.Length);
                    var result = new T[length];
                    global::System.Array.Copy(array, offset, result, 0, length);
                    return result;
                }

                public static bool IsKnownConstant(int value) => value > 3;
            }
        }

        namespace System
        {
            internal static class EnumAlgorithms
            {
                public static int Code = 13;
            }
        }

        namespace NetWasm.Correctness.CoreLibNamesakes
        {
            public struct Plain
            {
                public int Value;
            }

            public enum Color
            {
                Red,
                Green,
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input switch
                {
                    0 => Range(input + 5),
                    1 => Equal(input + 2),
                    2 => Named(input),
                    3 => Thrown(input + 4),
                    _ => throw new global::System.ArgumentOutOfRangeException(nameof(input)),
                };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string Show<T>(T value) => value!.ToString()!;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Range(int count)
                {
                    RuntimeHelpers.Calls = 0;
                    var values = new int[count];
                    for (var i = 0; i < count; i++) values[i] = i * 3;
                    var middle = values[1..4];
                    var shown = Show(new Plain { Value = middle[2] }).Length > 0 ? 1000 : 0;
                    return RuntimeHelpers.Calls * 10000 + shown + middle[0] * 100 + middle[2] +
                        (RuntimeHelpers.IsKnownConstant(count) ? 7 : 0);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Equal(int value)
                {
                    RuntimeHelpers.Calls = 0;
                    object left = new Plain { Value = value };
                    object right = new Plain { Value = value };
                    var parts = new[] { value, value + 1, value + 2 }[1..];
                    return (left.Equals(right) ? 1000 : 0) + (left.GetHashCode() == right.GetHashCode() ? 100 : 0) +
                        parts[0] * 10 + RuntimeHelpers.Calls;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Named(int value) =>
                    ((Color)(value - 1)).ToString().Length * 100 + global::System.EnumAlgorithms.Code;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Thrown(int value)
                {
                    try
                    {
                        throw new global::System.InvalidOperationException("abc" + value);
                    }
                    catch (global::System.InvalidOperationException caught)
                    {
                        return caught.Message.Length * 100 + global::System.EnumAlgorithms.Code;
                    }
                }

                public static int Trace() => 0;
            }
        }
        """;
}
