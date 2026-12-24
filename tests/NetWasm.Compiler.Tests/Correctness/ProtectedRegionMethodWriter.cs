// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Correctness;

// Writes the body of one random method over `int x`: loops, try blocks, filters, finally blocks, and every way out of
// them (break, continue, goto, return, throw, rethrow). A body calls S(number) at each step, asks Q() or T(x) for a
// decision and F() before each round of a loop, so it ends and its path can be told from the outside.
internal sealed class ProtectedRegionMethodWriter : IProtectedRegionMethodWriter
{
    public string Write(DeterministicFuzzRandom random)
    {
        var body = new Body(random, 4 + random.Next(13));
        return body.Block(new(InLoop: false, InFinally: false, []), depth: 0, statements: 4) + " return x;";
    }

    // What a statement may leave: a loop, the method (not from a finally block), and the labels after it.
    private readonly record struct Surroundings(bool InLoop, bool InFinally, ImmutableArray<string> Labels);

    private sealed class Body(DeterministicFuzzRandom random, int budget)
    {
        private const int DeepestStatement = 4;

        private static readonly string[][] _handlers =
        [
            ["InvalidOperationException"],
            ["Exception"],
            ["InvalidOperationException", "FormatException"],
            ["InvalidOperationException", "Exception"],
        ];

        private int _budget = budget;
        private int _number;

        public string Block(Surroundings around, int depth, int statements)
        {
            var written = new List<string>();
            for (var remaining = 1 + random.Next(statements); remaining > 0 && _budget-- > 0; remaining--)
            {
                if (depth <= DeepestStatement && Chance(30))
                {
                    var label = "L" + Number();
                    var inner = around with { Labels = around.Labels.Add(label) };
                    written.Add(Statement(inner, depth));
                    if (Chance(50)) written.Add(Statement(inner, depth));
                    written.Add($"{label}: {Step()}");
                }
                else
                {
                    written.Add(Statement(around, depth));
                }
            }
            return written.Count == 0 ? Step() : string.Join(' ', written);
        }

        private string Statement(Surroundings around, int depth)
        {
            var kind = random.Next(100);
            if (depth > DeepestStatement || kind < 22) return Step() + (Chance(30) ? " x++;" : "");
            if (kind < 36) return $"if ({Decision()}) {Leave(around)}";
            if (kind < 44)
            {
                var then = $"if ({Decision()}) {{ {Block(around, depth + 1, 2)} }}";
                return Chance(50) ? $"{then} else {{ {Block(around, depth + 1, 2)} }}" : then;
            }
            return kind < 62 ? Loop(around, depth) : Protected(around, depth);
        }

        private string Loop(Surroundings around, int depth)
        {
            var body = Block(around with { InLoop = true }, depth + 1, 3);
            switch (random.Next(4))
            {
                case 0: return $"while (F() && {Decision()}) {{ {body} }}";
                case 1: return $"do {{ {body} }} while (F() && {Decision()});";
                case 2:
                    var end = !around.InFinally && Chance(40) ? "return x;" : "break;";
                    return $"while (true) {{ if (!F()) {end} {body} }}";
                default:
                    var index = "i" + Number();
                    return $"for (var {index} = 0; {index} < 3; {index}++) {{ if (!F()) break; {body} }}";
            }
        }

        private string Protected(Surroundings around, int depth)
        {
            var written = $"try {{ {Block(around, depth + 1, 3)} }}";
            var handled = Chance(80);
            foreach (var type in handled ? _handlers[random.Next(_handlers.Length)] : [])
            {
                var filter = Chance(35) ? $" when ({Decision()})" : "";
                var leave = Chance(50) ? $" if ({Decision()}) {Leave(around)}" : "";
                var rethrow = Chance(5) ? " throw;" : "";
                written += $" catch ({type}){filter} {{ {Block(around, depth + 1, 2)}{leave}{rethrow} }}";
            }
            return handled && !Chance(25)
                ? written
                : $"{written} finally {{ {Block(new(InLoop: false, InFinally: true, []), depth + 2, 2)} }}";
        }

        private string Leave(Surroundings around)
        {
            List<string> ways =
            [
                "throw new InvalidOperationException();", "throw new InvalidOperationException();", "throw new FormatException();",
            ];
            if (around.InLoop) ways.AddRange(["break;", "break;", "continue;", "continue;"]);
            if (!around.InFinally) ways.Add("return x;");
            foreach (var label in around.Labels) ways.AddRange([$"goto {label};", $"goto {label};"]);
            return ways[random.Next(ways.Count)];
        }

        private string Decision() => random.Next(5) switch
        {
            0 or 1 => "Q()",
            2 => "x > 3",
            3 => "(x & 1) == 0",
            _ => "T(x)",
        };

        private string Step() => $"S({Number()});";

        private int Number() => ++_number;

        private bool Chance(int percent) => random.Next(100) < percent;
    }
}
