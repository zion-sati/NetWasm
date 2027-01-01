// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A number is unboxed from its own objects and from those of any enum of it, also of one that an edit adds. Any other object is refused.
public sealed class HotReloadUnboxedNumberTests(HotReloadProgramRunner programs)
{
    private static readonly string[] Numbers = ["sbyte", "byte", "short", "ushort", "int", "uint", "long", "ulong"];
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadUnboxedNumbers");

    // The methods that unbox are there before the edit, which leaves them as they are.
    [Theory]
    [InlineData("Number")]
    [InlineData("Known")]
    [InlineData("Other")]
    [InlineData("Address")]
    public void EachObjectIsTakenOrRefusedAsOnDesktop(string asked)
    {
        var (before, after) = (Source("", "0"), Source("Added", $"Taken({asked})"));
        var expected = DesktopEntryPoint.Run(after, 3);

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            Assert.Equal([0, expected], _edits.Follow(target, asked, "last", before, after));
    }

    // Though no code of the program lists its enums.
    [Theory]
    [InlineData("(int)(double)Held[0]", 1)]
    [InlineData("(int)(float)Held[1]", 2)]
    [InlineData("((Plain)Held[2]).Value", 3)]
    [InlineData("(int)Held[3]", 4)]
    public void AnEditThatIsTheFirstToUnboxTheTypeIsServed(string asked, int expected)
    {
        static string Source(string asked) => $$"""
            public enum Known { One = 4 }
            public struct Plain { public int Value; }
            public static class EntryPoint
            {
                private static readonly object[] Held = [1.5, 2.5f, new Plain { Value = 3 }, Known.One];
                private static int Edit() => {{asked}};
                public static int Run(int value) => Edit() + Held.Length - 4;
            }
            """;

        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            Assert.Equal([0, expected], _edits.Follow(target, asked, "last", Source("0"), Source(asked)));
    }

    private static string Source(string added, string asked) => $$"""
        using System;
        using System.Runtime.CompilerServices;

        {{Enums("Known")}}
        {{(added.Length == 0 ? "" : Enums(added))}}
        public struct Plain { public int Value; }
        public static class EntryPoint
        {
            private static int Number(int number, object item) => number switch { {{Cases(static number => $"(int)({number})item")}} };
            private static int Known(int number, object item) => number switch { {{Cases(static number => $"(int)(Known_{number})item")}} };
            private static int Other(int number, object item) => number switch
            {
                0 => (char)item, 1 => (bool)item ? 1 : 0, 2 => (int)(nint)item, 3 => (int)(nuint)item, 4 => (int)(float)item, 5 => ((Plain)item).Value, 6 => (int?)item ?? 5, _ => (int?)(Known_int?)item ?? 5,
            };
            private static int Address(int number, object item) => number switch { {{Cases(static number => $"(int)Unsafe.Unbox<{number}>(item)")}} };
            private static int Taken(Func<int, object, int> asked)
            {
                object?[] items = [(sbyte)1, (byte)1, (short)1, (ushort)1, 1, 1u, 1L, 1ul, 'a', true, (nint)1, (nuint)1, 1f, 1d, "1", new Plain { Value = 1 }, null, {{Items("Known")}}{{(added.Length == 0 ? "" : ", " + Items(added))}}];
                var answers = 17;
                for (var number = 0; number < 8; number++)
                {
                    foreach (var item in items)
                    {
                        int answer;
                        try { answer = asked(number, item!); }
                        catch (InvalidCastException) { answer = 2; }
                        catch (NullReferenceException) { answer = 3; }
                        answers = unchecked(answers * 31 + answer);
                    }
                }
                return answers;
            }
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + (value > 1000 ? Taken(Number) + Taken(Known) + Taken(Other) + Taken(Address) : 0);
        }
        """;

    private static string Enums(string name) => string.Join(" ", Numbers.Select(number => $"public enum {name}_{number} : {number} {{ One = 1 }}"));

    private static string Items(string name) => string.Join(", ", Numbers.Select(number => $"{name}_{number}.One"));

    private static string Cases(Func<string, string> answer) => string.Join(", ", Numbers.Select((number, at) => $"{(at == 7 ? "_" : at)} => {answer(number)}"));
}
