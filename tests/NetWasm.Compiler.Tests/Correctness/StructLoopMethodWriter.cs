// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Writes a method around one loop over a struct: whether the struct is a local or the argument, what else holds the
// address of its first field, and the loop's form, with a handler around the whole loop in some.
internal sealed class StructLoopMethodWriter(IStructLoopBodyWriter bodies) : IStructLoopMethodWriter
{
    private readonly IStructLoopBodyWriter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public string Write(DeterministicFuzzRandom random, StructLoopShape shape, string name)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var body = _bodies.Write(random, shape);
        var (parameter, copy) = random.Next(3) == 0 ? ("p", "") : ("start", $"{shape.TypeName} p = start; ");
        // An address taken ahead of the loop and used in it, which names one field and reaches the others.
        var (held, use) = random.Next(8) switch
        {
            0 => ($"{shape.ElementType}* q = &p.A; ", $" if (i % 3 == 0) q[i & 3] += ({shape.ElementType})(i + 1);"),
            1 => ($"ref {shape.ElementType} r = ref p.B; ", $" if (i % 3 == 0) Unsafe.Add(ref r, (i & 3) - 1) += ({shape.ElementType})(i + 1);"),
            _ => ("", ""),
        };
        var loop = Loop(random, body + use);
        return $$"""
            [MethodImpl(MethodImplOptions.NoInlining)]
                private static unsafe int {{name}}({{shape.TypeName}} {{parameter}}, int n)
                {
                    unchecked { {{copy}}{{held}}int t = 0; {{loop}} return t * 31 + p.Look(); }
                }
            """;
    }

    private static string Loop(DeterministicFuzzRandom random, string body) => random.Next(7) switch
    {
        0 => $"int i = 0; while (i < n) {{ {body} i++; }}",
        1 => $"int i = 0; do {{ {body} i++; }} while (i < n);",
        2 => $"for (int round = 0; round < 2; round++) {{ t += (int)p.C; for (int i = 0; i < n; i++) {{ {body} }} }}",
        3 => $"for (int round = 0; round < 3; round++) {{ try {{ for (int i = round; i < n; i++) {{ {body} }} }} " +
            "catch (InvalidOperationException) { t++; } t += (int)p.B; }",
        4 => $"try {{ for (int i = 0; i < n; i++) {{ {body} }} }} catch (InvalidOperationException) when (Seen((int)p.B)) {{ t += (int)p.D; }}",
        _ => $"for (int i = 0; i < n; i++) {{ {body} }}",
    };
}
