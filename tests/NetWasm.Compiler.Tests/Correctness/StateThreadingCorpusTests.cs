// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// State machines written by hand over a local: iterators read by a loop, with one yield, several, and one in a loop; a
// parser over a string with a state of a narrow enum; a machine whose states go to each other in a circle entered at either; a state
// copied before it is tested, tested by range, unsigned or masked; one kept where an exception, a filter or a finally sees
// it, or changed through a reference; one whose every state allocates and holds references across collections; and one with
// more states than a switch has cases. Every result matches desktop on every profile and target.
public sealed class StateThreadingCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.StateThreading;

        public enum Token : sbyte { Start = -1, Word, Number, Space, End }

        public sealed class Node(string name, Node next)
        {
            public readonly string Name = name;
            public readonly Node Next = next;
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => ListIterator(Values(20), 3) ^ ListIterator([], 1),
                1 => SeveralYields(7) ^ SeveralYields(-2),
                2 => YieldInLoop(Values(9)),
                3 => Parse("ab 12 c3 4d  xyz 99") ^ Parse("") ^ Parse(" "),
                4 => Circle(17, 0) ^ Circle(17, 1) ^ Circle(0, 1),
                5 => Tests(40),
                6 => Guarded(Values(12)),
                7 => Changed(9),
                8 => References(60),
                9 => Many(100, 5) ^ Many(3, 40),
                10 => SharedTry(Values(41)) ^ SharedTry(Values(12)),
                _ => Nested(6),
            };

            // A list's Where iterator as MoveNext leaves it once its fields are locals: state 1 starts, 2 resumes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ListIterator(int[] values, int divisor)
            {
                var state = 1;
                var index = 0;
                var current = 0;
                var hash = 17;
                while (true)
                {
                    var more = false;
                    switch (state)
                    {
                        case 1:
                            index = 0;
                            state = 2;
                            goto case 2;
                        case 2:
                            while (index < values.Length)
                            {
                                var item = values[index++];
                                if (item % divisor == 0)
                                {
                                    current = item;
                                    more = true;
                                    break;
                                }
                            }
                            break;
                    }
                    if (!more) return hash;
                    hash = Mix(hash, current);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SeveralYields(int seed)
            {
                var state = 0;
                var current = 0;
                var hash = 3;
                while (true)
                {
                    switch (state)
                    {
                        case 0: state = -1; current = seed; state = 1; break;
                        case 1: state = -1; current = seed * 2; state = 2; break;
                        case 2:
                            state = -1;
                            if (seed < 0) return hash;
                            current = seed * 3;
                            state = 3;
                            break;
                        case 3: state = -1; return Mix(hash, state);
                        default: return -1;
                    }
                    hash = Mix(hash, current);
                    hash = Mix(hash, state);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int YieldInLoop(int[] values)
            {
                var state = 0;
                var index = 0;
                var current = 0;
                var hash = 5;
                while (true)
                {
                    var number = state;
                    if (number != 0)
                    {
                        if (number != 1) return Mix(hash, 1000);
                        state = -1;
                        index++;
                    }
                    else
                    {
                        state = -1;
                        index = 0;
                    }
                    while (index < values.Length && (values[index] & 1) == 0) index++;
                    if (index >= values.Length) return hash;
                    current = values[index];
                    state = 1;
                    hash = Mix(hash, current);
                    if (hash == 12345) state = 7;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Parse(string text)
            {
                var state = Token.Start;
                var hash = 11;
                var number = 0;
                for (var index = 0; ; index++)
                {
                    var end = index == text.Length;
                    var c = end ? ' ' : text[index];
                    switch (state)
                    {
                        case Token.Start or Token.Space:
                            if (end) { state = Token.End; break; }
                            if (c == ' ') { state = Token.Space; break; }
                            number = c;
                            state = char.IsDigit(c) ? Token.Number : Token.Word;
                            break;
                        case Token.Word:
                            if (c != ' ') { number = Mix(number, c); break; }
                            hash = Mix(hash, number);
                            state = end ? Token.End : Token.Space;
                            break;
                        case Token.Number:
                            if (char.IsDigit(c)) { number = number * 10 + c - '0'; break; }
                            if (c != ' ') { number = -number; state = Token.Word; break; }
                            hash = Mix(hash, number + 1);
                            state = end ? Token.End : Token.Space;
                            break;
                    }
                    if (state == Token.End) return Mix(hash, index);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Circle(int steps, int first)
            {
                var state = 0;
                if (first != 0) state = 1;
                var hash = 1;
                while (steps-- > 0)
                {
                    if (state == 0) { hash = Mix(hash, 2); state = 1; }
                    else if (state == 1) { hash = Mix(hash, 3); state = (hash & 4) != 0 ? 2 : 0; }
                    else { hash = Mix(hash, 5); state = 0; }
                }
                return Mix(hash, state);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tests(int steps)
            {
                var state = int.MinValue;
                var hash = 1;
                for (var step = 0; step < steps; step++)
                {
                    var copy = state;
                    if (copy < -5) { hash = Mix(hash, 1); state = -3; }
                    else if ((uint)copy > 100u) { hash = Mix(hash, copy); state = 6; }
                    else if ((copy & 4) != 0) { hash = Mix(hash, copy + 7); state = int.MaxValue - 1; if (step > 9) state = 3; }
                    else if (copy - 3 == 0) { hash = Mix(hash, 9); state = 0; }
                    else { hash = Mix(hash, 13); state = step % 3 == 0 ? int.MinValue : -1; }
                }
                return Mix(hash, state);
            }

            // Each machine's state is seen where control goes on after an exception.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guarded(int[] values)
            {
                var hash = 1;
                var state = 0;
                for (var index = 0; index < 20; index++)
                {
                    try
                    {
                        switch (state)
                        {
                            case 0: state = 1; hash = Mix(hash, values[index]); break;
                            case 1: state = 2; hash = Mix(hash, values[index + 3]); break;
                            default: state = 0; hash = Mix(hash, values[index - 1]); break;
                        }
                    }
                    catch (IndexOutOfRangeException) when (state != 0)
                    {
                        hash = Mix(hash, state);
                        if (state == 2) state = 0;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        hash = Mix(hash, -7);
                    }
                }
                var outer = 0;
                for (var index = 0; index < 30; index++)
                {
                    if (outer == 0) { outer = 1; hash = Mix(hash, 21); continue; }
                    if (outer == 1)
                    {
                        outer = 2;
                        try { hash = Mix(hash, values[index]); }
                        catch (IndexOutOfRangeException) { hash = Mix(hash, 23); }
                        finally { hash = Mix(hash, 25); }
                        continue;
                    }
                    outer = 0;
                }
                return Mix(Mix(hash, state), outer);
            }

            // The code after the switch runs in three states and holds a region, which a copy of it would tear. The catch
            // leaves the machine, so every path to the switch knows the state.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedTry(int[] values)
            {
                var state = 0;
                var index = 0;
                var hash = 1;
                while (true)
                {
                    switch (state)
                    {
                        case 0: index = 3; state = 1; break;
                        case 1: index = 40; state = 2; break;
                        case 2: index = 5; state = 3; break;
                        default: return hash;
                    }
                    try { hash = Mix(hash, values[index]); }
                    catch (IndexOutOfRangeException) { return Mix(hash, 23); }
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Changed(int steps)
            {
                var state = 0;
                var hash = 1;
                while (steps-- > 0)
                {
                    switch (state)
                    {
                        case 0: state = 1; Advance(ref state, steps); break;
                        case 1: hash = Mix(hash, 3); state = 2; break;
                        case 2: hash = Mix(hash, 4); state = 0; break;
                        default: hash = Mix(hash, state); state = 0; break;
                    }
                }
                return Mix(hash, state);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Advance(ref int state, int steps) => state += steps % 4;

            // What each state holds must live through the allocations of the states after it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int References(int steps)
            {
                var state = 0;
                Node list = null;
                string name = null;
                int[] numbers = null;
                var hash = 1;
                for (var step = 0; step < steps; step++)
                {
                    switch (state)
                    {
                        case 0: name = "n" + step; state = 1; break;
                        case 1: numbers = Values(step % 7 + 1); state = 2; break;
                        case 2: list = new Node(name + numbers.Length, list); state = 3; break;
                        default:
                            hash = Mix(Mix(hash, list.Name.Length), numbers[^1] + name.Length);
                            if (step % 5 == 0) list = list.Next;
                            state = 0;
                            break;
                    }
                }
                for (var node = list; node != null; node = node.Next)
                {
                    foreach (var c in node.Name) hash = Mix(hash, c);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Many(int steps, int stride)
            {
                var state = 0;
                var hash = stride;
                while (steps-- > 0)
                {
                    switch (state)
                    {
                        case 0: state = 1; hash += 1; break;
                        case 1: state = 2; hash = Mix(hash, 1); break;
                        case 2: state = 3; hash ^= 5; break;
                        case 3: state = 4; hash = Mix(hash, 3); break;
                        case 4: state = 5; hash -= 9; break;
                        case 5: state = 6; hash = Mix(hash, 5); break;
                        case 6: state = 7; hash += stride; break;
                        case 7: state = 8; hash = Mix(hash, 7); break;
                        case 8: state = 9; hash ^= stride; break;
                        case 9: state = 0; hash = Mix(hash, 9); break;
                    }
                }
                return Mix(hash, state);
            }

            // One machine inside another's state.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int rounds)
            {
                var outer = 0;
                var hash = 1;
                while (true)
                {
                    if (outer == 0) { outer = 1; hash = Mix(hash, 3); }
                    else if (outer == 1)
                    {
                        var inner = 0;
                        var turns = 0;
                        while (true)
                        {
                            if (inner == 0) { inner = 1; turns = rounds; }
                            else if (turns-- > 0) hash = Mix(hash, turns);
                            else break;
                        }
                        if (--rounds < 0) outer = 2;
                    }
                    else return Mix(hash, outer);
                }
            }

            private static int[] Values(int count)
            {
                var values = new int[count];
                for (var index = 0; index < count; index++) values[index] = index * 7 % 11;
                return values;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void StateMachinesMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new("StateThreadingCorpus", "NetWasm.Correctness.StateThreading", Source, [.. Enumerable.Range(0, 12)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
