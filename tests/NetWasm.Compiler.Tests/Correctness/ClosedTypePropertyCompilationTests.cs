// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// typeof(T).IsValueType, IsEnum, IsPrimitive, IsGenericType and IsByRefLike in a method closed over each kind of type
// (primitives by keyword and by name, an enum, a struct, a nullable, a generic class, arrays, a string, object, a ref
// struct and a span) answer as desktop .NET does: the compiler folds them per closed type. So do generic definitions
// named by their tokens (typeof(Box<>)), whose identities have no generic parameters.
public sealed class ClosedTypePropertyCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ClosedTypePropertiesAnswerAsDesktop() =>
        runner.Run(new("ClosedTypeProperties", "ClosedTypeProperties", Source, [0, 1, 7])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;

        namespace ClosedTypeProperties;

        public enum Color { Red, Green }

        public struct Point { public int X; }

        public ref struct Window { public int Width; }

        public sealed class Box<T> { public T? Value; }

        public static class EntryPoint
        {
            private static int Code<T>() =>
                (typeof(T).IsValueType ? 1 : 0) | (typeof(T).IsEnum ? 2 : 0) | (typeof(T).IsPrimitive ? 4 : 0) |
                (typeof(T).IsGenericType ? 8 : 0) | (typeof(T).IsByRefLike ? 16 : 0);

            private static int RefCode<T>() where T : allows ref struct =>
                (typeof(T).IsValueType ? 1 : 0) | (typeof(T).IsByRefLike ? 16 : 0) | (typeof(T).IsGenericType ? 8 : 0);

            public static int Run(int input)
            {
                int[] codes =
                [
                    Code<int>(), Code<Int32>(), Code<bool>(), Code<char>(), Code<double>(), Code<nint>(),
                    Code<decimal>(), Code<string>(), Code<object>(), Code<Color>(), Code<Point>(), Code<int?>(),
                    Code<Box<int>>(), Code<int[]>(), Code<Color[]>(), Code<Box<Color>[]>(),
                    RefCode<Window>(), RefCode<Span<int>>(), RefCode<ReadOnlySpan<char>>(), RefCode<Point>(),
                ];
                var hash = input;
                int[] definitions =
                [
                    (typeof(Box<>).IsValueType ? 1 : 0) | (typeof(Box<>).IsEnum ? 2 : 0) |
                        (typeof(Box<>).IsPrimitive ? 4 : 0) | (typeof(Box<>).IsGenericType ? 8 : 0) |
                        (typeof(Box<>).IsByRefLike ? 16 : 0),
                    (typeof(Nullable<>).IsValueType ? 1 : 0) | (typeof(Nullable<>).IsGenericType ? 8 : 0),
                    (typeof(Span<>).IsValueType ? 1 : 0) | (typeof(Span<>).IsGenericType ? 8 : 0) |
                        (typeof(Span<>).IsByRefLike ? 16 : 0),
                ];
                foreach (var code in codes) hash = hash * 37 + code;
                foreach (var code in definitions) hash = hash * 37 + code;
                return hash;
            }
        }
        """;
}
