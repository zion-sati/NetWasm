// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Methods that return a nullable of a struct with references, whose result waits in the caller's frame while the method and
// the box it goes to allocate. Each struct has its references at other offsets, so no two can share that storage.
public sealed class ExpressionNullableStructResultCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ANullableStructWithReferencesIsReturnedAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("NullableStructResults", Cases));

    private const string Cases = """
            public struct Named
            {
                public int Id;
                public string Name;
                public string Text => Id + Name;
            }
            public struct Pair
            {
                public string First;
                public long Number;
                public string Second;
            }
            public struct Tagged<T>
            {
                public long A;
                public int B;
                public T Value;
                public object Tag;
            }
            public class Source
            {
                public string Prefix = "p";
                public virtual Named? Find(int id) => id < 0 ? null : new Named { Id = id, Name = Text(Prefix, id) };
                public Pair? Last => new Pair { First = Text("f", 1), Number = 1L << 40, Second = Text("s", 2) };
            }
            public sealed class Other : Source
            {
                public override Named? Find(int id) { var named = new Named { Name = Text("o", id) }; named.Id = named.Name.Length; return named; }
            }
            public delegate Named? Finder(int id);
            public delegate DateTime? Days(int days);
            public static string Text(string prefix, int id) { var garbage = new string[id & 7]; return prefix + id + garbage.Length; }
            public static Named? Make(int id) => id < 0 ? null : new Named { Name = Text("m", id), Id = Text("i", id).Length };
            public static Pair? Pairs(int id) => id < 0 ? null : new Pair { First = Text("a", id), Number = id, Second = Text("b", id) };
            public static Tagged<T>? Tag<T>(T value, int id) => id < 0 ? null : new Tagged<T> { A = id, B = id + 1, Value = value, Tag = Text("t", id) };
            private static string Show(Named? named) => named is { } value ? value.Text : "null";
            private static string Show(Pair? pair) => pair is { } value ? value.First + "/" + value.Number + "/" + value.Second : "null";

            public static object OfAStaticMethod()
            {
                Expression<Func<int, Named?>> tree = id => Make(id);
                var run = tree.Compile();
                return new object[] { Show(run(3)), Show(run(-1)), Show(run(12)) };
            }
            public static object OfAVirtualMethodAndAProperty()
            {
                Expression<Func<Source, int, Named?>> find = (source, id) => source.Find(id);
                Expression<Func<Source, Pair?>> last = source => source.Last;
                var run = find.Compile();
                return new object[] { Show(run(new Source(), 4)), Show(run(new Source(), -4)), Show(run(new Other(), 5)), Show(last.Compile()(new Other())) };
            }
            public static object OfSeveralTypesInOneTree()
            {
                Expression<Func<int, string>> tree = id =>
                    Make(id).Value.Name + Pairs(id).Value.Second + Tag("x", id).Value.Tag + Tag(id, id).Value.Value + Make(-1).HasValue + Pairs(id + 1).Value.First;
                var run = tree.Compile();
                return new object[] { run(1), run(20) };
            }
            public static object InALoop()
            {
                Expression<Func<int, object>> tree = id => Pairs(id);
                var run = tree.Compile();
                var kept = new object[40];
                for (var index = 0; index < kept.Length; index++) kept[index] = run(index);
                var text = "";
                foreach (var pair in kept) text += Show((Pair)pair) + " ";
                return text;
            }
            public static object OfADynamicInvoke()
            {
                Finder find = id => Make(id);
                Days days = count => count < 0 ? null : new DateTime(2026, 1, 1).AddDays(count);
                return new object[]
                {
                    Show((Named?)find.DynamicInvoke(6)), find.DynamicInvoke(-6) == null,
                    ((DateTime)days.DynamicInvoke(31)).Month, days.DynamicInvoke(-1) == null,
                };
            }
        """;
}
