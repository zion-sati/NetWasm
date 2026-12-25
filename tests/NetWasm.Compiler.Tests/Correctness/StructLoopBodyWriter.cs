// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Writes statements that read the struct's fields and statements that change them: by name, in a call, in an inlined
// method, and through the address of another field. A call that can throw after it changed a field is in most loops
// inside a handler, which the loop goes on from.
internal sealed class StructLoopBodyWriter : IStructLoopBodyWriter
{
    private const int MostStatements = 4;

    private static readonly string[] _fields = ["A", "B", "C", "D"];
    private static readonly string[] _conditions = ["", "", "if ((i & 1) == 0) ", "if (i % 3 == 1) ", "if (i > 5) "];
    private static readonly string[] _throwing = ["p.ChangeAndThrow(i);", "p.Add(i);", "p.Deeper(i);"];
    private static readonly string[] _throwingValues = [.. _throwing, "p.ShortenAndThrow(i);", "p.ShortenAndThrow(i);"];

    public string Write(DeterministicFuzzRandom random, StructLoopShape shape)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(shape);
        // A loop that reads no field has nothing to keep in a local.
        var statements = new List<string> { Read(random, shape) };
        for (var count = 1 + random.Next(MostStatements); count > 0; count--)
        {
            var statement = random.Next(4) switch
            {
                0 => Read(random, shape),
                1 => Any(random, _conditions) + Change(random, shape),
                _ => Guarded(random, Any(random, _conditions) + Any(random, shape.HasValues ? _throwingValues : _throwing)),
            };
            statements.Insert(random.Next(statements.Count + 1), statement);
        }
        return string.Join(' ', statements);
    }

    private static string Read(DeterministicFuzzRandom random, StructLoopShape shape)
    {
        var field = $"t = t * 31 + (int)p.{Any(random, _fields)};";
        return shape.HasValues
            ? Any(random, [field, "t = t * 31 + (int)p.Values[i];", "if (i < p.Values.Length) t = t * 31 + (int)p.Values[i];", "t += p.Values.Length;"])
            : field;
    }

    private static string Change(DeterministicFuzzRandom random, StructLoopShape shape)
    {
        var value = $"({shape.ElementType})(i * 7 + 3)";
        string[] changes =
        [
            $"p.{Any(random, _fields)} += {value};", "p.Change(i);", "p.AddPastFirst(i);", "p.AddPastFirstInACall(i);",
            $"Unsafe.Add(ref p.A, {random.Next(_fields.Length)}) += {value};", $"Unsafe.Add(ref p.D, -(i & 3)) += {value};",
            $"MemoryMarshal.CreateSpan(ref p.A, 4)[i & 3] += {value};", $"(&p.A)[i & 3] += {value};",
            $"StorePast(ref p.B, {value});",
        ];
        return Any(random, changes);
    }

    private static string Guarded(DeterministicFuzzRandom random, string statement) => random.Next(6) switch
    {
        0 => statement,
        1 => $"try {{ {statement} }} catch (InvalidOperationException) {{ t = t * 5 + (int)p.{Any(random, _fields)}; }}",
        2 => $"try {{ {statement} }} catch (InvalidOperationException) when (Seen((int)p.{Any(random, _fields)})) {{ t++; }}",
        3 => $"try {{ try {{ {statement} }} finally {{ t += (int)p.{Any(random, _fields)}; }} }} catch (InvalidOperationException) {{ t++; }}",
        4 => $"try {{ {statement} t += (int)p.{Any(random, _fields)}; }} catch (InvalidOperationException) {{ t++; }}",
        _ => $"try {{ {statement} }} catch (InvalidOperationException) {{ t++; }}",
    };

    private static string Any(DeterministicFuzzRandom random, string[] choices) => choices[random.Next(choices.Length)];
}
