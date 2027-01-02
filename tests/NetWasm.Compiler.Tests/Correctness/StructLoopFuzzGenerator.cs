// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Correctness;

// A program of random loops over structs from each recorded seed. Run(input) runs every eighth method for several counts
// and returns a hash of the results and the exceptions. Desktop .NET's run decides it.
internal sealed class StructLoopFuzzGenerator(IStructLoopMethodWriter methods) : IStructLoopFuzzGenerator
{
    private const int Inputs = 8;
    private const int Methods = 64;

    private static readonly ImmutableArray<StructLoopShape> _shapes =
        [.. from element in new[] { "int", "long", "short", "byte", "uint" }
            from hasValues in new[] { false, true }
            select new StructLoopShape(element, hasValues)];

    private readonly IStructLoopMethodWriter _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public GeneratedCorpusCase Generate(int seed)
    {
        var random = new DeterministicFuzzRandom(unchecked((uint)seed));
        var name = $"StructLoopFuzz{unchecked((uint)seed):X8}";
        var written = Enumerable.Range(0, Methods)
            .Select(index => (Shape: _shapes[random.Next(_shapes.Length)], Index: index))
            .Select(method => (method.Shape, Source: _methods.Write(random, method.Shape, "M" + method.Index)))
            .ToImmutableArray();
        var cases = string.Join("\n            ", Enumerable.Range(0, Inputs).Select(input =>
            $"case {input}: " + string.Concat(Enumerable.Range(0, Methods).Where(index => index % Inputs == input)
                .Select(index => Call(index, written[index].Shape))) + "break;"));
        return new(name, "StructLoopFuzz", seed, ImmutableDictionary<string, string>.Empty,
            new(name, $"NetWasm.Correctness.Fuzz.{name}",
                Source(name, string.Join("\n\n", _shapes.Select(Struct)), string.Join("\n\n    ", written.Select(method => method.Source)), cases),
                [.. Enumerable.Range(0, Inputs)])
            {
                AllowUnsafe = true,
            });
    }

    private static string Call(int index, StructLoopShape shape) =>
        $"foreach (var n in Counts) try {{ Add(M{index}({shape.TypeName}.Create(n), n)); }} " +
        "catch (InvalidOperationException) { Add(1); } catch (IndexOutOfRangeException) { Add(2); } ";

    private static string Struct(StructLoopShape shape)
    {
        var type = shape.ElementType;
        var (kind, values, create) = shape.HasValues
            ? ("ref struct", $$"""

                public Span<{{type}}> Values;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public void ShortenAndThrow(int by)
                {
                    if (by % 4 != 2) return;
                    Values = Values.Slice(Values.Length / 4, Values.Length / 2);
                    throw new InvalidOperationException();
                }
            """, $"; var values = new {type}[24]; for (int i = 0; i < values.Length; i++) values[i] = ({type})(i * 5 + 1); made.Values = values")
            : ("struct", "", "");
        return $$"""
            [StructLayout(LayoutKind.Sequential)]
            public {{kind}} {{shape.TypeName}}
            {
                public {{type}} A, B, C, D;
            {{values}}

                public static {{shape.TypeName}} Create(int seed)
                {
                    unchecked { var made = new {{shape.TypeName}} { A = ({{type}})seed, B = 2, C = 3, D = 4 }{{create}}; return made; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public void Change(int by) { unchecked { C += ({{type}})by; } }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public void ChangeAndThrow(int by)
                {
                    unchecked { B += ({{type}})by; if (by % 5 == 3) throw new InvalidOperationException(); D += ({{type}})by; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public void Deeper(int by) => ChangeAndThrow(by + 1);

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public void Add(int by)
                {
                    if ((by & 3) != 1) { unchecked { B += ({{type}})by; } }
                    else AddSlow(by);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private void AddSlow(int by)
                {
                    unchecked { B += ({{type}})(by * 3); C++; if (by > 4) throw new InvalidOperationException(); }
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public void AddPastFirst(int by) { unchecked { Unsafe.Add(ref A, by & 3) += ({{type}})by; } }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public void AddPastFirstInACall(int by) { unchecked { Unsafe.Add(ref A, by & 3) += ({{type}})by; } }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public readonly int Look() { unchecked { return (int)A + (int)B * 3 + (int)C * 7 + (int)D * 11; } }
            }
            """;
    }

    private static string Source(string name, string structs, string bodies, string cases) => $$"""
        #pragma warning disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.Fuzz.{{name}};

        {{structs}}

        public static class EntryPoint
        {
            private static readonly int[] Counts = [0, 1, 2, 7, 16, 23, 30];
            private static uint _total;

            {{bodies}}

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StorePast<T>(ref T field, T value) => Unsafe.Add(ref field, 1) = value;

            // A filter that keeps what it saw and takes the exception.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Seen(int value) { Add(value); return true; }

            private static void Add(int value) => _total = unchecked((_total ^ (uint)value) * 16777619u);

            public static int Trace() => (int)_total;

            public static int Run(int input)
            {
                _total = 2166136261u;
                switch (input)
                {
                    {{cases}}
                }
                return (int)_total;
            }
        }
        """;
}
