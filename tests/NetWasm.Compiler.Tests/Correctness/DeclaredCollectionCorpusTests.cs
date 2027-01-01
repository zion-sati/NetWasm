// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

using static CompilerTestSupport;

// Collections a method gets as their class and reads as an IEnumerable<T>, against desktop .NET. A class that extends List
// may give the interface another enumerator, and the program passes such lists to the same methods. Lists are null, empty,
// changed in the loop and left early, and lambdas and arguments throw.
public sealed class DeclaredCollectionCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CollectionsReadThroughTheInterfaceMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("DeclaredCollection", "NetWasm.Correctness.DeclaredCollection", Source, [.. Enumerable.Range(0, Shapes * 5)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = Switches,
        });

    // The enumerator is in the method's locals where the list is a List. The call stays where a list that extends it may have one of its
    // own; Odd has a copy for each class its callers pass, so in the general one all lists have the List's.
    [Fact]
    public void AListIsReadWithoutABoxAndADerivedOneThroughTheInterface()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DeclaredCollection", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [.. assets.Framework], "NetWasm.Correctness.DeclaredCollection.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O3)
        {
            FeatureSwitches = Switches,
        });
        var methods = compilation.Program.Methods.Values.ToLookup(static method => method.Method.Definition.Name);

        Assert.NotEmpty(methods["Odd"]);
        Assert.All(methods["Odd"], method => Assert.Equal(0, Calls(method)));
        Assert.Equal(1, Calls(Assert.Single(methods["FilteredSum"])));

        static int Calls(ManagedMethodBody method)
        {
            var code = method.Body.Instructions;
            Assert.DoesNotContain(code, static instruction => instruction.Operation == CilOperation.Box);
            return code.Count(static instruction =>
                instruction is { Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value.Definition.Name: "GetEnumerator" } });
        }
    }

    private static readonly ImmutableDictionary<string, bool> Switches =
        ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false);

    private const int Shapes = 26;

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Text;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.DeclaredCollection;

        public sealed class RefusedException(string message) : Exception(message);

        // Its own enumerator behind the interface, List's behind the class.
        public sealed class Doubled : List<int>, IEnumerable<int>
        {
            IEnumerator<int> IEnumerable<int>.GetEnumerator()
            {
                EntryPoint.Log.Append("own,");
                for (var index = 0; index < Count; index++) yield return this[index] * 2;
            }
        }

        public class Plain : List<int>;

        // A struct enumerator that logs its Dispose, in a class another extends.
        public class Steps(int count) : IEnumerable<int>
        {
            public struct Enumerator(int count) : IEnumerator<int>
            {
                private int _at;

                public readonly int Current => _at * 3;

                readonly object IEnumerator.Current => Current;

                public bool MoveNext() => _at < count && ++_at <= count;

                public void Reset() => _at = 0;

                public readonly void Dispose() => EntryPoint.Log.Append('d').Append(_at);
            }

            public int Count => count;

            IEnumerator<int> IEnumerable<int>.GetEnumerator() => new Enumerator(count);

            IEnumerator IEnumerable.GetEnumerator() => new Enumerator(count);
        }

        public sealed class Backwards(int count) : Steps(count), IEnumerable<int>
        {
            IEnumerator<int> IEnumerable<int>.GetEnumerator()
            {
                for (var step = Count; step > 0; step--) yield return step;
            }
        }

        // An enumerator that throws where it is told to.
        public sealed class Refusing(string where, List<int> list) : IEnumerable<int>
        {
            private struct Enumerator(string where, List<int> list) : IEnumerator<int>
            {
                private int _next;

                public readonly int Current => list[_next - 1];

                readonly object IEnumerator.Current => Current;

                public bool MoveNext()
                {
                    if (_next == 1 && where == "moved") throw new RefusedException(where);
                    return _next++ < list.Count;
                }

                public void Reset() => _next = 0;

                public readonly void Dispose()
                {
                    EntryPoint.Log.Append('d').Append(_next);
                    if (where == "disposed") throw new RefusedException(where);
                }
            }

            public IEnumerator<int> GetEnumerator() => where == "made" ? throw new RefusedException(where) : new Enumerator(where, list);

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public static class EntryPoint
        {
            public static readonly StringBuilder Log = new();

            private static readonly int[] s_counts = [0, 1, 2, 7, 40];

            private static List<int> s_list;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                Log.Clear();
                var count = s_counts[input % 5];
                string result;
                try
                {
                    result = Shape(input / 5, count);
                }
                catch (Exception exception)
                {
                    result = exception switch
                    {
                        RefusedException => "refused " + exception.Message,
                        InvalidOperationException => "changed",
                        ArgumentNullException => "null argument",
                        NullReferenceException => "null",
                        _ => "other",
                    };
                }

                var hash = 17;
                foreach (var letter in result + "|" + Log) hash = unchecked(hash * 31 + letter);
                return hash;
            }

            private static string Shape(int shape, int count) => shape switch
            {
                0 => Odd(Numbers(count), 1) + "," + Odd([], 2),
                1 => Odd(new Doubled { 1, 2, count }, 3) + "," + Odd(new Plain { 3, count }, 4),
                2 => count < 2 ? Odd(null, 5) : count == 2 ? FilteredSum(null, 6) : Lazily(null, count),
                3 => ThrowsAheadOfTheCall(Numbers(count), count),
                4 => Changed(Numbers(count), 3),
                5 => Throws(Numbers(count), 10) + Throws(new Doubled { 5, count }, 14),
                6 => LeftEarly(Numbers(count), 9) + LeftEarly(new Plain { 9, 1 }, 9),
                7 => FilteredSum(Numbers(count), 4) + "," + FilteredSum(new Doubled { count, 9 }, 4),
                8 => Chains(Numbers(count), count / 3) + Chains(new Doubled { count, 2, 7 }, 3),
                9 => Together(Numbers(count), Numbers(count / 2)) + Together(new Doubled { 1, count }, Numbers(3)) + Together(Numbers(2), new Doubled { 4 }),
                10 => Pairwise(Numbers(count), Numbers(count / 2 + 1)) + Pairwise(new Plain { 1, 2 }, new Doubled { 3, 4, 5 }),
                11 => Nested(Numbers(count % 9), Numbers(3)) + Nested(Numbers(2), new Doubled { 1, count }),
                12 => Joined(Numbers(count), Numbers(count / 2)),
                13 => Lazily(Numbers(count), 5) + Lazily(new Doubled { 6, count }, 5),
                14 => Others([.. Numbers(count)], new(Numbers(count)), new(Numbers(count)), new(Numbers(count)), new(Numbers(count))),
                15 => Values(Numbers(count).Distinct().ToDictionary(static number => number, static number => number * 3)),
                16 => Stepped(new Steps(count), 15) + Stepped(new Backwards(count), 3),
                17 => Replaced(Numbers(count)),
                18 => FromAField(count),
                19 => Texts([.. Numbers(count).Select(static number => "n" + number)], "n1") + Texts([], ""),
                20 => Refused(new("made", Numbers(count))) + Refused(new("moved", Numbers(count))) + Refused(new("disposed", Numbers(count))) + Refused(new("", Numbers(count))),
                21 => OneInAnother(Numbers(count), Numbers(count / 2), -1) + OneInAnother(Numbers(count), Numbers(3), 7) + OneInAnother(new Doubled { 1, 9 }, Numbers(count), 0) + Unread(Numbers(count)),
                22 => InHandlers(Numbers(count)) + InHandlers(new Doubled { 3, count }),
                23 => AsObjects([.. Numbers(count).Select(static number => number == 7 ? null : "n" + number)]),
                24 => Awaited(Numbers(count)) + Awaited(new Doubled { 2, count }),
                _ => OfATypeParameter(new Doubled { 1, count }, 4) + OfATypeParameter(new Steps(count), 5) + OfATypeParameter(count == 2 ? null : new Backwards(count), 3),
            };

            // The call for the enumerator takes the address of the collection.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OfATypeParameter<T>(T source, int salt) where T : IEnumerable<int>
            {
                foreach (var number in source) salt = unchecked(salt * 7 + number);
                return salt + ",";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> Numbers(int count)
            {
                var numbers = new List<int>();
                for (var index = 0; index < count; index++) numbers.Add(index * 7 % 11);
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Odd(List<int> list, int salt)
            {
                var sum = salt;
                foreach (var number in (IEnumerable<int>)list)
                {
                    if ((number & 1) != 0) sum = unchecked(sum * 5 + number);
                }

                return sum + "";
            }

            private static int Refuse(int count) => count > 1 ? throw new RefusedException("ahead " + count) : count;

            private static IEnumerable<int> Logged(List<int> list)
            {
                Log.Append("list,");
                return list;
            }

            private static string Read(IEnumerable<int> source, int first)
            {
                Log.Append("read,");
                foreach (var number in source) first = first * 3 + number;
                return first + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThrowsAheadOfTheCall(List<int> list, int count) => Read(Logged(list), Refuse(count));

            // The list says so at the element after the one it is changed at.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(List<int> list, int last)
            {
                foreach (var number in (IEnumerable<int>)list)
                {
                    Log.Append(number).Append(',');
                    if (number == last) list.Add(number);
                }

                return "all";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throws(List<int> list, int refused)
            {
                var sum = 0;
                try
                {
                    foreach (var number in list.Where(number => number != refused ? number > 1 : throw new RefusedException("at " + sum))) sum += number;
                }
                catch (RefusedException exception)
                {
                    return exception.Message;
                }

                return sum + "";
            }

            private static IEnumerable<int> Guarded(IEnumerable<int> source)
            {
                try
                {
                    foreach (var number in source) yield return number + 1;
                }
                finally
                {
                    Log.Append("finally,");
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LeftEarly(List<int> list, int last)
            {
                var sum = 0;
                foreach (var number in Guarded(list))
                {
                    if (number == last + 1) return "left " + sum;
                    sum += number;
                }

                return "all " + sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilteredSum(List<int> list, int limit)
            {
                var sum = 0;
                foreach (var number in Above(list, limit)) sum = unchecked(sum * 3 + number);
                return sum + "";
            }

            private static IEnumerable<int> Above(IEnumerable<int> source, int limit)
            {
                foreach (var number in source)
                {
                    if (number > limit) yield return number;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Chains(List<int> list, int limit)
            {
                IEnumerable<int> source = list;
                return source.Where(number => number > limit).Select(number => number + limit).Sum() + "," + source.Where(number => number < limit).Count() + "," +
                    string.Join('-', source.Where(number => number != limit).ToArray()) + "," + source.Any(number => number == limit) + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Together(List<int> first, List<int> second)
            {
                var sum = 0;
                foreach (var number in first.Concat(second)) sum = unchecked(sum * 3 + number);
                return sum + ";";
            }

            private static IEnumerable<int> Products(IEnumerable<int> first, IEnumerable<int> second)
            {
                using var other = second.GetEnumerator();
                foreach (var number in first)
                {
                    if (!other.MoveNext()) yield break;
                    yield return number * other.Current;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Pairwise(List<int> first, List<int> second)
            {
                var sum = 0;
                foreach (var (one, two) in first.Zip(second)) sum = unchecked(sum * 3 + one * two);
                foreach (var number in Products(first, second)) sum = unchecked(sum * 5 + number);
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(List<int> outer, List<int> inner)
            {
                var sum = 0;
                foreach (var one in (IEnumerable<int>)outer)
                {
                    foreach (var two in (IEnumerable<int>)inner) sum = unchecked(sum * 3 + one * two);
                }

                return sum + "," + outer.Where(one => inner.Any(two => two == one)).Count() + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Joined(List<int> first, List<int> second)
            {
                var sum = 0;
                foreach (var number in first.Join(second, static one => one, static two => two + 1, static (one, two) => one * 10 + two)) sum = unchecked(sum * 3 + number);
                return sum + "";
            }

            // Nothing is read before the first element is asked for.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Lazily(List<int> list, int limit)
            {
                var query = Above(list, limit);
                Log.Append("made,");
                list.Add(limit + 1);
                using var numbers = query.GetEnumerator();
                var text = "";
                while (numbers.MoveNext()) text += numbers.Current + ",";
                return text + numbers.MoveNext();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Others(HashSet<int> set, Queue<int> queue, Stack<int> stack, LinkedList<int> linked, SortedSet<int> sorted)
            {
                var sum = 0;
                foreach (var number in (IEnumerable<int>)set) sum = unchecked(sum * 3 + number);
                foreach (var number in (IEnumerable<int>)queue) sum = unchecked(sum * 3 + number);
                foreach (var number in (IEnumerable<int>)stack) sum = unchecked(sum * 3 + number);
                foreach (var number in (IEnumerable<int>)linked) sum = unchecked(sum * 3 + number);
                foreach (var number in (IEnumerable<int>)sorted) sum = unchecked(sum * 3 + number);
                return sum + "," + set.Where(static number => number > 3).Count() + queue.Where(static number => number > 3).Sum();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Values(Dictionary<int, int> map)
            {
                var sum = 0;
                foreach (var pair in (IEnumerable<KeyValuePair<int, int>>)map) sum = unchecked(sum * 3 + pair.Key - pair.Value);
                foreach (var value in (IEnumerable<int>)map.Values) sum = unchecked(sum * 3 + value);
                foreach (var key in (IEnumerable<int>)map.Keys) sum = unchecked(sum * 3 + key);
                return sum + "," + map.Values.Where(static value => value > 6).Sum();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Stepped(Steps steps, int last)
            {
                var sum = 0;
                foreach (var number in (IEnumerable<int>)steps)
                {
                    if (number == last) break;
                    sum += number;
                }

                foreach (var number in (IEnumerable<int>)steps)
                {
                    if (number == last + 3) throw new RefusedException("steps " + sum);
                    sum += number;
                }

                return sum + ";";
            }

            // The loop goes on over the list it began with.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Replaced(List<int> list)
            {
                var sum = 0;
                foreach (var number in (IEnumerable<int>)list)
                {
                    list = [number, number];
                    sum = unchecked(sum * 3 + number);
                }

                foreach (var number in (IEnumerable<int>)list) sum = unchecked(sum * 3 + number);
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FromAField(int count)
            {
                s_list = count == 7 ? new Doubled { 3, 4 } : Numbers(count);
                var sum = 0;
                foreach (var number in s_list.Where(static number => number > 2))
                {
                    s_list = null;
                    sum = unchecked(sum * 3 + number);
                }

                return sum + "" + (s_list is null);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Texts(List<string> list, string left)
            {
                var text = "";
                foreach (var item in (IEnumerable<string>)list)
                {
                    if (item != left) text += item;
                }

                return text + "," + list.Where(item => item.Length > left.Length).Count();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Refused(Refusing source)
            {
                var sum = 1;
                try
                {
                    foreach (var number in (IEnumerable<int>)source) sum = unchecked(sum * 3 + number);
                }
                catch (RefusedException exception)
                {
                    return sum + exception.Message + ",";
                }

                return sum + ",";
            }

            private static IEnumerable<int> Between(IEnumerable<int> outer, IEnumerable<int> inner)
            {
                try
                {
                    foreach (var one in outer)
                    {
                        yield return one;
                        try
                        {
                            foreach (var two in inner)
                            {
                                if (two > 3) yield return -two;
                            }
                        }
                        finally
                        {
                            Log.Append("in,");
                        }
                    }
                }
                finally
                {
                    Log.Append("out,");
                }
            }

            private static IEnumerable<int> Passed(IEnumerable<int> source, int left)
            {
                try
                {
                    foreach (var number in source)
                    {
                        if (left-- == 0) yield break;
                        yield return number;
                    }
                }
                finally
                {
                    Log.Append("passed,");
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OneInAnother(List<int> outer, List<int> inner, int last)
            {
                var sum = 0;
                foreach (var number in Passed(Between(outer, inner), 30))
                {
                    sum = unchecked(sum * 3 + number);
                    if (number == last) break;
                }

                return sum + ",";
            }

            // Disposed before its first element, and twice after it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Unread(List<int> list)
            {
                var items = Between(list, list).GetEnumerator();
                items.Dispose();
                var text = "" + items.MoveNext();
                items = Between(list, list).GetEnumerator();
                text += items.MoveNext();
                items.Dispose();
                items.Dispose();
                return text + items.MoveNext();
            }

            private static bool HasOdd(IEnumerable<int> source)
            {
                foreach (var number in source)
                {
                    if ((number & 1) != 0) return true;
                }

                return false;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InHandlers(List<int> list)
            {
                var sum = 0;
                try
                {
                    try
                    {
                        throw new RefusedException("first");
                    }
                    catch (RefusedException) when (HasOdd(list))
                    {
                        foreach (var number in (IEnumerable<int>)list) sum = unchecked(sum * 3 + number);
                        throw;
                    }
                    finally
                    {
                        foreach (var number in (IEnumerable<int>)list)
                        {
                            if (number == 3) continue;
                            sum = unchecked(sum * 5 + number);
                        }
                    }
                }
                catch (RefusedException)
                {
                    sum++;
                }

                return sum + ",";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string AsObjects(List<string> list)
            {
                var text = "";
                foreach (var item in (IEnumerable<object>)list) text += item ?? "-";
                foreach (var item in (IEnumerable)list) text += ((string)item)?.Length;
                return text;
            }

            private static async Task<int> SumAfter(List<int> list, Task gate)
            {
                var sum = 0;
                foreach (var number in (IEnumerable<int>)list)
                {
                    await gate;
                    sum = unchecked(sum * 3 + number);
                }

                return sum;
            }

            // The loop is left at its first element until the gate opens.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Awaited(List<int> list)
            {
                var gate = new TaskCompletionSource();
                var sum = SumAfter(list, gate.Task);
                Log.Append(sum.IsCompleted);
                gate.SetResult();
                return sum.GetAwaiter().GetResult() + ",";
            }
        }
        """;
}
