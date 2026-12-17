// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A virtual call on a sealed type's object beside a generic instantiation over that type whose value is only ever null:
// the instantiation's call (AppendFormatted<T>'s ToString, an assertion's message) names the sealed type's override and
// admits no receiver, and the one-method rewrite renames the other call to that override too. The renamed call keeps
// what reached it, and the override's slot use gets the targets those receivers run, whatever the null-only call
// admitted. The unsealed, non-null and null-receiver cases are controls. Each case is its own program, so the null-only
// instantiation is the only other call of the override in it, as in a user's program.
public sealed class NullOnlyInstantiationReceiverTests(CorrectnessTestRunner runner)
{
    private const string Namespace = "NetWasm.Correctness.NullOnlyInstantiation";

    private sealed record Shape(string Name, string Declarations, string Body);

    private static readonly Shape[] Cases =
    [
        new("Interpolated", """
            public sealed class Thing { public override string ToString() => "thing"; }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static Thing? Nothing() => null;
            }
            """, """
            var thing = new Thing();
            var text = thing.ToString();
            return Hash(text + $"[{Values.Nothing()}]") + input;
            """),
        new("InterpolatedOpen", """
            public class Thing { public override string ToString() => "thing"; }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static Thing? Nothing() => null;
            }
            """, """
            var thing = new Thing();
            var text = thing.ToString();
            return Hash(text + $"[{Values.Nothing()}]") + input;
            """),
        new("InterpolatedNonNull", """
            public sealed class Thing { public override string ToString() => "thing"; }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static Thing? Something() => new();
            }
            """, """
            var thing = new Thing();
            var text = thing.ToString();
            return Hash(text + $"[{Values.Something()}]") + input;
            """),
        new("SecurityElement", """
            public sealed class ValueCheck<T>(T? value)
            {
                public bool IsNull() => value is null;
                public string Describe() => value?.ToString() ?? "null";
            }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static SecurityElement? NoElement() => null;
            }
            """, """
            var element = new SecurityElement("PermissionSet");
            element.AddAttribute("class", "System.Security.PermissionSet");
            var text = element.ToString();
            var check = new ValueCheck<SecurityElement>(Values.NoElement());
            return Hash(text + check.Describe()) + (check.IsNull() ? 1 : 2) + input;
            """),
        new("AwaitedAssertion", """
            public sealed class ValueCheck<T>(T? value)
            {
                public async Task<bool> IsNullAsync()
                {
                    await Task.CompletedTask;
                    if (value is not null) throw new InvalidOperationException("Expected null but was " + value.ToString());
                    return true;
                }
            }

            public static class Tests
            {
                public static async Task<int> ElementText()
                {
                    await Task.CompletedTask;
                    var element = new SecurityElement("PermissionSet");
                    element.AddAttribute("version", "1");
                    return EntryPoint.Hash(element.ToString());
                }

                public static async Task<int> NullElement() =>
                    await new ValueCheck<SecurityElement>(Values.NoElement()).IsNullAsync() ? 1 : 2;
            }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static SecurityElement? NoElement() => null;
            }
            """, """
            return Tests.ElementText().GetAwaiter().GetResult() + Tests.NullElement().GetAwaiter().GetResult() + input;
            """),
        new("LoopAndConstant", """
            public sealed class Thing
            {
                private int _calls;
                public override string ToString() => "thing" + _calls++;
            }

            public static class Repeat
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Times(Thing thing, int times)
                {
                    var hash = 0;
                    for (var index = 0; index < times; index++) hash = hash * 31 + EntryPoint.Hash(thing.ToString()) + index;
                    return hash;
                }
            }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static Thing? Nothing() => null;
            }
            """, """
            var thing = new Thing();
            return Repeat.Times(thing, 3) + Repeat.Times(thing, input + 1) + Hash($"[{Values.Nothing()}]");
            """),
        new("NullReceiver", """
            public sealed class Thing { public override string ToString() => "thing"; }

            public static class Calls
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string Format<T>(T value) => value!.ToString()!;
            }

            public static class Values
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static Thing? Nothing() => null;
            }
            """, """
            var thing = new Thing();
            var text = thing.ToString();
            var caught = 0;
            try { Calls.Format(Values.Nothing()); } catch (NullReferenceException) { caught += 1; }
            try { Values.Nothing()!.ToString(); } catch (NullReferenceException) { caught += 2; }
            return Hash(text) * 4 + caught + input;
            """),
    ];

    public static TheoryData<string, FinalWasmOptimization> Cells
    {
        get
        {
            var cells = new TheoryData<string, FinalWasmOptimization>();
            foreach (var shape in Cases)
            {
                foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None, FinalWasmOptimization.O1,
                    FinalWasmOptimization.Oz, FinalWasmOptimization.O3])
                {
                    cells.Add(shape.Name, optimization);
                }
            }
            return cells;
        }
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void CallsMatchDesktop(string name, FinalWasmOptimization optimization)
    {
        var shape = Cases.Single(candidate => candidate.Name == name);
        runner.Run(new("NullOnly" + name, Namespace, Program(shape), [0, 1])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
    }

    private static string Program(Shape shape) => $$"""
        #nullable enable
        using System;
        using System.Runtime.CompilerServices;
        using System.Security;
        using System.Threading.Tasks;

        namespace {{Namespace}};

        {{shape.Declarations}}

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                {{shape.Body}}
            }

            public static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }
        }
        """;
}
