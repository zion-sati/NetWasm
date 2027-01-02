// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Objects that wait on the stack while the arguments after them are made, against desktop .NET: a query under the lambda of
// the operator called on it, and a method's own objects under arguments that branch, call, throw or change the object's
// local. Fusion loads such an object right before the call instead, so what ran before what, and what each argument was,
// must stay. Every step is logged. The levels are named, as None and O0 fuse nothing.
public sealed class HeldArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsHeldUnderArgumentsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("HeldArguments", "NetWasm.Correctness.HeldArguments", Source, [.. Enumerable.Range(0, 32)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.HeldArguments;

        public sealed class Meter(string name, int level)
        {
            public int Level = level;
            public volatile int Peak;
            public string Name { get; } = name;

            public string Read(int added, long wide, double scale, string unit) =>
                Name + ":" + (Level + added) + ":" + wide + ":" + (long)(scale * 4) + ":" + unit;

            public bool TryRead((int Low, string Text) range, ref int found, out string text)
            {
                text = Name + range.Text;
                found += Level;
                return Level > range.Low;
            }

            public static string Join(Meter first, Meter second, Func<int, int> change) =>
                first.Name + change(first.Level) + second.Name + change(second.Level);
        }

        public sealed class RefusedException(string message) : Exception(message);

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                var even = (input & 1) == 0;
                try
                {
                    Log((input >> 1) switch
                    {
                        0 => Folded(Names(6), even ? "x" : "yy"),
                        1 => AnyLong(Names(even ? 4 : 0)) ? "any" : "none",
                        2 => Longest(Names(even ? 5 : 0)).ToString(),
                        3 => Total(Names(5), even ? 2 : 3).ToString(),
                        4 => FirstAfter(Names(4), even ? "n1" : "n3"),
                        5 => Folded(even ? null : new List<string>(), "x"),
                        6 => OrderOfArguments(even ? 3 : 0, throws: false),
                        7 => OrderOfArguments(3, throws: even),
                        8 => NullLambda(even ? Names(2) : null),
                        9 => LambdaThrows(Names(4), even ? "n0" : "n2"),
                        10 => Reading(even),
                        11 => Trying(even),
                        12 => ChangedWhileItWaits(even),
                        13 => TwoWait(even),
                        14 => StoredBehindAPrefix(even),
                        _ => InATry(Names(3), even),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentNullException missing => "no " + missing.ParamName,
                        InvalidOperationException => "nothing there",
                        _ => "another",
                    });
                }
                var sum = s_log.Length;
                foreach (var letter in s_log) sum = sum * 31 + letter;
                return sum;
            }

            private static void Log(string text) => s_log += text + ";";

            private static List<string> Names(int count)
            {
                var names = new List<string>();
                for (var index = 0; index < count; index++) names.Add("n" + index.ToString());
                return names;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Folded(List<string> names, string seed) =>
                names.Where(static name => { Log("test " + name); return name != "n1"; })
                    .Aggregate(seed, static (text, name) => { Log("add " + name); return text + name; });

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AnyLong(List<string> names) =>
                names.Where(static name => name != "n0").Any(static name => { Log("any " + name); return name == "n2"; });

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Longest(List<string> names) =>
                names.Where(static name => name != "n0").Max(static name => { Log("max " + name); return name[1] % 4; });

            // The second lambda captures, so a closure is made as well.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Total(List<string> names, int times) =>
                names.Where(static name => name != "n0").Sum(name => { Log("sum " + name); return name[1] * times; });

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FirstAfter(List<string> names, string after) =>
                names.Where(static name => name != "n1").First(name => { Log("first " + name); return string.CompareOrdinal(name, after) > 0; });

            // The source is asked for first, then the seed, then the delegate, and nothing is read before all are there.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OrderOfArguments(int count, bool throws) =>
                Counted(count).Where(static name => { Log("test " + name); return name != "c1"; }).Aggregate(Seed(count), Made(throws));

            private static IEnumerable<string> Counted(int count)
            {
                Log("started");
                try
                {
                    for (var index = 0; index < count; index++) yield return "c" + index.ToString();
                }
                finally
                {
                    Log("disposed");
                }
            }

            private static string Seed(int count)
            {
                Log("seed");
                return count > 2 ? "many" : "few";
            }

            private static Func<string, string, string> Made(bool throws)
            {
                Log("made");
                return throws ? throw new RefusedException("no delegate") : static (text, name) => text + name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NullLambda(List<string> names) =>
                names.Where(static name => name != "n0").Aggregate(Seed(1), (Func<string, string, string>)null);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LambdaThrows(List<string> names, string last) =>
                names.Where(static name => { Log("test " + name); return true; }).Aggregate("",
                    (text, name) => name == last ? throw new RefusedException(text + name) : text + name);

            // An argument of each kind above the object, some of them made by branches.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Reading(bool even) =>
                new Meter("r", 5).Read(even ? 1 : Next(2), even ? long.MaxValue : -1L, even ? 0.5 : 2.25, even ? "m" : Text("cm"));

            private static int Next(int value)
            {
                Log("next");
                return value + 1;
            }

            private static string Text(string text)
            {
                Log("text");
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Trying(bool even)
            {
                var found = 7;
                var read = new Meter("t", 5).TryRead((even ? 3 : Next(8), even ? "low" : "high"), ref found, out var text);
                return read + text + found;
            }

            // The arguments give the object's local another object while the first one waits.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedWhileItWaits(bool even)
            {
                var meter = new Meter("old", 1);
                var text = meter.Read((meter = even ? new Meter("new", 20) : new Meter("other", 30)).Level, 2, 3, even ? "a" : "b");
                return text + meter.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoWait(bool even) =>
                Meter.Join(new Meter("one", even ? 1 : 2), new Meter("two", even ? 3 : 4), static level => { Log("change " + level); return level * 2; });

            // The store of a volatile field is one instruction with its prefix.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string StoredBehindAPrefix(bool even)
            {
                var meter = new Meter("v", 1);
                meter.Peak = even ? 4 : Next(9);
                meter.Level = even ? 6 : Next(11);
                return meter.Read(meter.Peak, 0, 0, "p");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InATry(List<string> names, bool even)
            {
                var text = "";
                try
                {
                    text = names.Where(static name => name != "n0").Aggregate("t",
                        even ? static (all, name) => all + name : static (all, name) => throw new RefusedException(name));
                }
                catch (RefusedException exception)
                {
                    text = "caught " + exception.Message;
                }
                finally
                {
                    Log("left");
                }
                return text;
            }
        }
        """;
}
