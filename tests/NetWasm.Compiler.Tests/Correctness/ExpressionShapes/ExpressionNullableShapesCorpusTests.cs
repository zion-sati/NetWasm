// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Nullable values in expression trees: their members, coalescing with a conversion, and conditional logic over bool?. Also
// structs, whose copies are independent and whose variables, fields and elements a member can change in place.
public sealed class ExpressionNullableShapesCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void NullableMembersCoalescingAndLogicRunAsOnDesktop() =>
        runner.Run(ExpressionShapesFixture.Create("Nullables", Cases));

    private const string Cases = """
            public struct Point { public int X; public Point(int x) => X = x; public override string ToString() => "P" + X; }
            public enum Color { Red, Green }
            public sealed class Item { public int? Count; public bool? Flag; public Point? Point { get; set; } public Color? Color; public DateTime? When; }
            private static object Both<T, U>(Expression<Func<T?, U>> read, T value) where T : struct
            {
                var run = read.Compile();
                Log.Result(run(value));
                return run(null);
            }

            public static object HasValueInt() => Both<int, bool>(v => v.HasValue, 5);
            public static object ValueInt() => Both<int, int>(v => v.Value, 5);
            public static object HasValueBool() => Both<bool, bool>(v => v.HasValue, false);
            public static object ValueBool() => Both<bool, bool>(v => v.Value, false);
            public static object ValueStruct() => Both<Point, int>(v => v.Value.X, new Point(3));
            public static object HasValueStruct() => Both<Point, bool>(v => v.HasValue, new Point(3));
            public static object ValueEnum() => Both<Color, bool>(v => v.Value == Color.Green, Color.Green);
            public static object ValueDecimal() => Both<decimal, decimal>(v => v.Value + 1m, 2.5m);
            public static object ValueDate() => Both<DateTime, int>(v => v.Value.Year, new DateTime(2026, 1, 2));
            public static object GetValueOrDefaultInt() => Both<int, int>(v => v.GetValueOrDefault(), 5);
            public static object GetValueOrDefaultBool() => Both<bool, bool>(v => v.GetValueOrDefault(), true);
            public static object GetValueOrDefaultStruct() => Both<Point, int>(v => v.GetValueOrDefault().X, new Point(4));
            public static object GetValueOrGiven() => Both<int, int>(v => v.GetValueOrDefault(9), 5);
            public static object GetValueOrGivenStruct() => Both<Point, int>(v => v.GetValueOrDefault(new Point(8)).X, new Point(4));
            public static object GetHashCodeInt() => Both<int, int>(v => v.GetHashCode(), 5);
            public static object EqualsSame() => Both<int, bool>(v => v.Equals(5), 5);
            public static object EqualsNull() => Both<int, bool>(v => v.Equals(null), 5);
            // Its Equals answers true for a null, which it is never asked.
            public struct Yes { public override bool Equals(object other) => other is null or Yes; public override int GetHashCode() => 1; }
            public struct HoldsYes { public Yes? Inner; }
            public class YesHolder { public Yes? Field = new Yes(); public Yes? Property => Field; public HoldsYes Outer = new() { Inner = new Yes() }; }
            public static object EqualsNullOfAnEqualityOfItsOwn() => Both<Yes, bool>(v => v.Equals(null), new Yes());
            public static object EqualsValueOfAnEqualityOfItsOwn() => Both<Yes, bool>(v => v.Equals(new Yes()), new Yes());
            public static object EqualsNullOfMembers()
            {
                Expression<Func<YesHolder, Yes?[], bool[]>> tree = (holder, array) => new[]
                    { holder.Field.Equals(null), holder.Property.Equals(null), holder.Outer.Inner.Equals(null), array[0].Equals(null), array[1].Equals(null) };
                var answers = tree.Compile()(new YesHolder(), new Yes?[] { new Yes(), null });
                return Array.ConvertAll(answers, answer => (object)answer);
            }
            public static object ToStringInt() => Both<int, string>(v => v.ToString(), 5);
            public static object ToStringStruct() => Both<Point, string>(v => v.ToString(), new Point(3));
            public static object GetHashCodeEnum() => Both<Color, bool>(v => v.GetHashCode() == 1, Color.Green);
            public static object EqualsAnotherType() => Both<int, bool>(v => v.Equals(5L), 5);
            public static object GetTypeOfValue() => Both<int, bool>(v => v.GetType() == typeof(int), 5);
            public static object MemberChain()
            {
                Expression<Func<Item, bool>> test = i => i.Count.HasValue && i.Count.Value > 3;
                var run = test.Compile();
                return new object[] { run(new Item { Count = 4 }), run(new Item { Count = 1 }), run(new Item()) };
            }
            public static object PropertyChain()
            {
                Expression<Func<Item, int>> read = i => i.Point.Value.X;
                return read.Compile()(new Item { Point = new Point(6) });
            }
            public static object PropertyChainNull()
            {
                Expression<Func<Item, int>> read = i => i.Point.Value.X;
                return read.Compile()(new Item());
            }
            public static object ValueByFactory()
            {
                var value = Expression.Parameter(typeof(int?));
                var read = Expression.Lambda<Func<int?, int>>(Expression.MakeMemberAccess(value, Tree.Member<int?, int>(v => v.Value)), value).Compile();
                return new object[] { read(3) };
            }

            private static object AndAlso(bool? a, bool? b) =>
                Tree.Run<bool?>(Expression.AndAlso(
                    Expression.Block(Tree.Step(1), Tree.Const<bool?>(a)), Expression.Block(Tree.Step(2), Tree.Const<bool?>(b))));
            private static object OrElse(bool? a, bool? b) =>
                Tree.Run<bool?>(Expression.OrElse(
                    Expression.Block(Tree.Step(1), Tree.Const<bool?>(a)), Expression.Block(Tree.Step(2), Tree.Const<bool?>(b))));
            public static object AndAlsoTable() => new object[]
            {
                AndAlso(true, true), AndAlso(true, false), AndAlso(true, null), AndAlso(false, true), AndAlso(false, false),
                AndAlso(false, null), AndAlso(null, true), AndAlso(null, false), AndAlso(null, null),
            };
            public static object OrElseTable() => new object[]
            {
                OrElse(true, true), OrElse(true, false), OrElse(true, null), OrElse(false, true), OrElse(false, false),
                OrElse(false, null), OrElse(null, true), OrElse(null, false), OrElse(null, null),
            };
            public static object AndAlsoRightThrows() =>
                Tree.Run<bool?>(Expression.AndAlso(Tree.Const<bool?>(null), Tree.Throw<bool?>(4)));
            public static object AndAlsoInStack() =>
                Tree.Run<bool>(Expression.Equal(Tree.Const<bool?>(true), Expression.AndAlso(Tree.Const<bool?>(true),
                    Expression.TryCatch(Tree.Throw<bool?>(1), Expression.Catch(typeof(Stop), Tree.Const<bool?>(true))))));

            private static object Coalesce<T, U, V>(T left, U right) =>
                Tree.Run<V>(Expression.Coalesce(Tree.Const<T>(left), Tree.Const<U>(right)));
            public static object CoalesceSame() => new object[]
            {
                Coalesce<int?, int, int>(1, 2), Coalesce<int?, int, int>(null, 2), Coalesce<int?, int?, int?>(null, 2),
                Coalesce<int?, int?, int?>(null, null), Coalesce<string, string, string>(null, "x"), Coalesce<string, object, object>("y", 5),
            };
            public static object CoalesceWidensLeft() => new object[]
            {
                Coalesce<int?, long, long>(1, 2), Coalesce<int?, long, long>(null, 2), Coalesce<int?, long?, long?>(1, 2),
                Coalesce<int?, long?, long?>(null, null), Coalesce<byte?, double, double>(3, 0.5), Coalesce<char?, int, int>('a', 1),
            };
            public static object CoalesceWidensRight() => new object[]
            {
                Coalesce<long?, int, long>(1, 2), Coalesce<long?, int, long>(null, 2), Coalesce<double?, float, double>(null, 0.5f),
                Coalesce<long?, int?, long?>(null, 7), Coalesce<long?, int?, long?>(null, null),
            };
            public static object CoalesceConverts()
            {
                Expression<Func<int?, string>> convert = v => "n" + v.Value;
                Expression<Func<int, string>> convertValue = v => "v" + v;
                Func<int?, LambdaExpression, string> run = (left, conversion) =>
                    Tree.Run<string>(Expression.Coalesce(Tree.Const<int?>(left), Tree.Const("none"), conversion));
                return new object[] { run(4, convert), run(null, convert), run(4, convertValue), run(null, convertValue) };
            }
            public static object CoalesceConvertsReference()
            {
                Expression<Func<string, int>> length = text => LengthOf(text);
                Func<string, int> run = left => Tree.Run<int>(Expression.Coalesce(Tree.Const<string>(left), Tree.Const(-1), length));
                return new object[] { run("four"), run(null) };
            }
            public static int LengthOf(string text) => text.Length;
            public static object CoalesceConversionCaptures()
            {
                var add = Expression.Parameter(typeof(int));
                var value = Expression.Parameter(typeof(int));
                var body = Expression.Coalesce(Tree.Const<int?>(4), Tree.Const(0), Expression.Lambda<Func<int, int>>(Expression.Add(value, add), value));
                return Expression.Lambda<Func<int, int>>(body, add).Compile()(10);
            }
            public static object CoalesceAssign()
            {
                Expression<Func<int?, int?>> twice = v => v * 2;
                var x = Tree.Var<int?>();
                return Tree.Run<int>(Expression.Block([x], Expression.Assign(x, Tree.Const<int?>(null)),
                    Expression.Assign(x, Expression.Convert(Expression.Coalesce(x, Tree.Const(3)), typeof(int?))), Expression.Coalesce(x, Tree.Const(0))));
            }
            public static object NullableArgument() => Both<int, int>(v => Take(v), 5);
            public static int Take(int? value) => value ?? -7;
            public struct Named { public string Text; public int Number; public Named(string text, int number) { Text = text; Number = number; } }
            public class Order
            {
                public int? Number; public Named? Name; public decimal? Price; public static long? Total;
                public DateTime? When { get; set; } public decimal? Discount { get; set; } public Color? Shade { get; set; }
                public Order() { }
                public Order(int? number, string text, decimal? price) { Number = number; Name = text == null ? null : new Named(text, 1); Price = price; }
                public virtual string Describe(int? count, string text, Named? name, double? rate) =>
                    (count ?? -1) + text + (name is { } n ? n.Text + n.Number : "-") + (rate ?? 0.5);
            }
            public sealed class Rush : Order
            {
                public override string Describe(int? count, string text, Named? name, double? rate) => "rush" + base.Describe(count, text, name, rate);
            }
            public struct Counter { public int Count; public int Next() => ++Count; }
            public static object NullableValueIsACopy()
            {
                var value = Tree.Var<Counter?>();
                var next = Tree.Method<Counter, int>(c => c.Next());
                Expression Call(Expression receiver) => Expression.Call(receiver, next);
                Expression Property(string which) => which == "value"
                    ? Expression.MakeMemberAccess(value, Tree.Member<Counter?, Counter>(v => v.Value))
                    : Expression.Call(value, Tree.Method<Counter?, Counter>(v => v.GetValueOrDefault()));
                return Tree.Run<int>(Expression.Block([value],
                    Expression.Assign(value, Tree.Const<Counter?>(new Counter { Count = 3 })),
                    Call(Property("value")), Call(Property("default")), Call(Property("value"))));
            }
            public static object StructVariableIsACopy()
            {
                var (first, second) = (Tree.Var<Counter>(), Tree.Var<Counter>());
                var next = Tree.Method<Counter, int>(c => c.Next());
                return Tree.Run<int>(Expression.Block([first, second],
                    Expression.Assign(first, Tree.Const(new Counter { Count = 3 })), Expression.Assign(second, first),
                    Expression.Call(second, next), Expression.Call(second, next), Expression.Call(first, next)));
            }
            public class Holder { public Counter Field; }
            private static Expression Next(Expression receiver) => Expression.Call(receiver, Tree.Method<Counter, int>(c => c.Next()));
            private static Expression CountOf(Expression counter) => Expression.MakeMemberAccess(counter, Tree.Member<Counter, int>(c => c.Count));
            private static Expression<Func<int>> Lambda(ParameterExpression[] variables, params Expression[] body) =>
                Expression.Lambda<Func<int>>(Expression.Block(variables, body));
            public static object StructConstantIsACopy()
            {
                var counter = Tree.Var<Counter>();
                var run = Lambda([counter], Expression.Assign(counter, Tree.Const(new Counter { Count = 3 })), Next(counter), Next(counter)).Compile();
                return new object[] { run(), run() };
            }
            public static object StructDefaultIsACopy()
            {
                var counter = Tree.Var<Counter>();
                var run = Lambda([counter], Expression.Assign(counter, Expression.Default(typeof(Counter))), Next(counter), Next(counter)).Compile();
                return new object[] { run(), run() };
            }
            public static object StructArgumentIsACopy()
            {
                var counter = Tree.Var<Counter>();
                var sum = Tree.Method(() => Sum(default, 0));
                return Lambda([counter], Next(counter), Expression.Call(sum, counter, Next(counter))).Compile()();
            }
            public static int Sum(Counter counter, int next) => counter.Count * 10 + next;
            public static object StructAssignmentValueIsACopy()
            {
                var (first, second) = (Tree.Var<Counter>(), Tree.Var<Counter>());
                return Lambda([first, second], Expression.Assign(first, Expression.Assign(second, Tree.Const(new Counter { Count = 3 }))),
                    Next(first), Next(first), Next(second)).Compile()();
            }
            public static object StructCapturedVariableChanges()
            {
                var counter = Tree.Var<Counter>();
                var inner = Expression.Lambda<Func<int>>(Next(counter));
                return Lambda([counter], Expression.Invoke(inner), Expression.Invoke(inner), Next(counter)).Compile()();
            }
            public static object StructFieldChanges()
            {
                var holder = new Holder { Field = new Counter { Count = 3 } };
                var field = Expression.MakeMemberAccess(Tree.Const(holder), Tree.Member<Holder, Counter>(h => h.Field));
                return new object[] { Lambda([], Next(field), Next(field)).Compile()(), holder.Field.Count };
            }
            public static object StructElementChanges()
            {
                var array = new[] { new Counter { Count = 3 } };
                var element = Expression.ArrayAccess(Tree.Const(array), Tree.Const(0));
                return new object[] { Lambda([], Next(element), Next(element)).Compile()(), array[0].Count };
            }
            public struct Outer { public Counter Inner; public readonly Counter Fixed; public Outer(int count) { Inner = new Counter { Count = count }; Fixed = Inner; } }
            public class Nest { public Outer Field = new Outer(3); public Outer[] Array = { new Outer(5), new Outer(6) }; public static Outer Shared = new Outer(7); }
            private static Expression Inner(Expression outer) => Expression.MakeMemberAccess(outer, Tree.Member<Outer, Counter>(o => o.Inner));
            public static object StructNestedFieldChanges()
            {
                var nest = new Nest();
                var field = Inner(Expression.MakeMemberAccess(Tree.Const(nest), Tree.Member<Nest, Outer>(n => n.Field)));
                return new object[] { Lambda([], Next(field), Next(field)).Compile()(), nest.Field.Inner.Count };
            }
            public static object StructNestedElementChangesOnce()
            {
                var nest = new Nest();
                var array = Expression.MakeMemberAccess(Tree.Const(nest), Tree.Member<Nest, Outer[]>(n => n.Array));
                var run = Lambda([], Next(Inner(Expression.ArrayIndex(array, Tree.Step(1))))).Compile();
                return new object[] { run(), run(), nest.Array[0].Inner.Count, nest.Array[1].Inner.Count };
            }
            public static object StructStaticFieldChanges()
            {
                var field = Inner(Expression.MakeMemberAccess(null, Shared()));
                return new object[] { Lambda([], Next(field), Expression.Assign(CountOf(field), Expression.Add(CountOf(field), Tree.Const(10)))).Compile()(), Nest.Shared.Inner.Count };
            }
            private static MemberInfo Shared() => ((MemberExpression)((Expression<Func<Outer>>)(() => Nest.Shared)).Body).Member;
            public static object StructReadOnlyFieldStays()
            {
                var outer = Tree.Var<Outer>();
                var field = Expression.MakeMemberAccess(outer, Tree.Member<Outer, Counter>(o => o.Fixed));
                return Lambda([outer], Expression.Assign(outer, Tree.Const(new Outer(3))), Next(field), Next(field)).Compile()();
            }
            public static object StructVariableFieldChanges()
            {
                var outer = Tree.Var<Outer>();
                return Lambda([outer], Expression.Assign(outer, Tree.Const(new Outer(3))), Next(Inner(outer)), Next(Inner(outer))).Compile()();
            }
            public static object StructFieldMemberAssigned()
            {
                var holder = new Holder { Field = new Counter { Count = 3 } };
                var field = Expression.MakeMemberAccess(Tree.Const(holder), Tree.Member<Holder, Counter>(h => h.Field));
                return new object[] { Lambda([], Expression.Assign(CountOf(field), Tree.Const(8)), CountOf(field)).Compile()(), holder.Field.Count };
            }
            // A struct taken out of a nullable or an object, or held by one, is a copy.
            public static object StructFromNullableIsACopy()
            {
                var (counter, nullable) = (Tree.Var<Counter>(), Tree.Var<Counter?>());
                return Lambda([counter, nullable], Expression.Assign(nullable, Tree.Const<Counter?>(new Counter { Count = 3 })),
                    Expression.Assign(counter, Expression.Convert(nullable, typeof(Counter))), Next(counter), Next(counter),
                    Expression.Add(Expression.Multiply(Next(counter), Tree.Const(10)), CountOf(Expression.Convert(nullable, typeof(Counter))))).Compile()();
            }
            public static object StructInNullableIsACopy()
            {
                var (counter, nullable) = (Tree.Var<Counter>(), Tree.Var<Counter?>());
                return Lambda([counter, nullable], Next(counter), Expression.Assign(nullable, Expression.Convert(counter, typeof(Counter?))),
                    Next(counter), Next(counter), CountOf(Expression.Convert(nullable, typeof(Counter)))).Compile()();
            }
            public static object StructCoalescedIsACopy()
            {
                var (counter, nullable) = (Tree.Var<Counter>(), Tree.Var<Counter?>());
                return Lambda([counter, nullable], Expression.Assign(nullable, Tree.Const<Counter?>(new Counter { Count = 3 })),
                    Expression.Assign(counter, Expression.Coalesce(nullable, Expression.Default(typeof(Counter)))), Next(counter), Next(counter),
                    CountOf(Expression.Convert(nullable, typeof(Counter)))).Compile()();
            }
            public static object StructNullableVariablesAreCopies()
            {
                var (first, second) = (Tree.Var<Counter?>(), Tree.Var<Counter?>());
                var counter = Tree.Var<Counter>();
                return Lambda([first, second, counter], Expression.Assign(first, Tree.Const<Counter?>(new Counter { Count = 3 })),
                    Expression.Assign(second, first), Expression.Assign(counter, Expression.Convert(second, typeof(Counter))), Next(counter),
                    CountOf(Expression.Convert(first, typeof(Counter)))).Compile()();
            }
            public static object StructUnboxedIsACopy()
            {
                object box = new Counter { Count = 3 };
                var counter = Tree.Var<Counter>();
                int Run(Expression value) => Lambda([counter], Expression.Assign(counter, value), Next(counter), Next(counter)).Compile()();
                return new object[]
                {
                    Run(Expression.Convert(Expression.Constant(box, typeof(object)), typeof(Counter))), Run(Expression.Unbox(Expression.Constant(box, typeof(object)), typeof(Counter))),
                    Run(Expression.Convert(Expression.TypeAs(Expression.Constant(box, typeof(object)), typeof(Counter?)), typeof(Counter))),
                    ((Counter)box).Count,
                };
            }
            public static object StructConvertedReceiverIsACopy()
            {
                object box = new Counter { Count = 3 };
                var converted = Expression.Convert(Expression.Constant(box, typeof(object)), typeof(Counter));
                return new object[] { Lambda([], Next(converted), Next(converted)).Compile()(), ((Counter)box).Count };
            }
            public static object StructUnboxedReceiverChanges()
            {
                object box = new Counter { Count = 3 };
                var unboxed = Expression.Unbox(Expression.Constant(box, typeof(object)), typeof(Counter));
                return new object[] { Lambda([], Next(unboxed), Next(unboxed)).Compile()(), ((Counter)box).Count };
            }
            public static object StructNullableAndItsBoxAreCopies()
            {
                var (nullable, box) = (Tree.Var<Counter?>(), Tree.Var<object>());
                var change = Next(Expression.Unbox(box, typeof(Counter)));
                return Lambda([nullable, box], Expression.Assign(nullable, Tree.Const<Counter?>(new Counter { Count = 3 })),
                    Expression.Assign(box, Expression.Convert(nullable, typeof(object))), change,
                    Expression.Assign(nullable, Expression.TypeAs(box, typeof(Counter?))), change,
                    CountOf(Expression.Convert(nullable, typeof(Counter)))).Compile()();
            }
            public static object StructCoalesceConversionIsACopy()
            {
                var (nullable, value) = (Tree.Var<Counter?>(), Tree.Var<Counter>());
                return Lambda([nullable], Expression.Assign(nullable, Tree.Const<Counter?>(new Counter { Count = 3 })),
                    Expression.Coalesce(nullable, Tree.Const(0), Expression.Lambda<Func<Counter, int>>(Next(value), value)),
                    CountOf(Expression.Convert(nullable, typeof(Counter)))).Compile()();
            }
            public static object StructBoxedIsACopy()
            {
                var (counter, box) = (Tree.Var<Counter>(), Tree.Var<object>());
                return Lambda([counter, box], Next(counter), Expression.Assign(box, Expression.Convert(counter, typeof(object))),
                    Next(counter), CountOf(Expression.Convert(box, typeof(Counter)))).Compile()();
            }
            public static object StructFromBlockIsACopy()
            {
                var (first, second) = (Tree.Var<Counter>(), Tree.Var<Counter>());
                return Lambda([first, second], Next(first), Expression.Assign(second, Expression.Block(Next(first), first)), Next(second), Next(second),
                    Next(Expression.Block(first)), Next(Expression.Condition(Tree.Const(true), first, second)),
                    Expression.Add(Expression.Multiply(CountOf(first), Tree.Const(10)), CountOf(second))).Compile()();
            }
            public static object StructReturnedIsACopy()
            {
                var (counter, other) = (Tree.Var<Counter>(), Tree.Var<Counter>());
                var read = Expression.Call(Tree.Method(() => Read(null)), Expression.Lambda<Func<Counter>>(counter));
                return Lambda([counter, other], Next(counter), Expression.Assign(other, read), Next(other), Next(other), Next(counter),
                    Expression.Add(Expression.Multiply(CountOf(counter), Tree.Const(10)), CountOf(other))).Compile()();
            }
            public static Counter Read(Func<Counter> read) => read();
            public static object StructInvokedParameterIsACopy()
            {
                var (counter, parameter) = (Tree.Var<Counter>(), Tree.Var<Counter>());
                return Lambda([counter], Next(counter), Expression.Invoke(Expression.Lambda<Func<Counter, int>>(Next(parameter), parameter), counter),
                    Next(counter)).Compile()();
            }
            public static object StructRuntimeVariableIsACopy()
            {
                var counter = Tree.Var<Counter>();
                var held = Tree.Var<IRuntimeVariables>();
                var run = Expression.Lambda<Func<object[]>>(Expression.Block([counter, held], Next(counter),
                    Expression.Assign(held, Expression.RuntimeVariables(counter)),
                    Expression.Call(Tree.Method(() => ReadTwice(null, null)), held, Expression.Lambda<Func<int>>(Next(counter))))).Compile();
                return run();
            }
            public static object[] ReadTwice(IRuntimeVariables variables, Func<int> next)
            {
                var before = variables[0];
                next();
                object given = new Counter { Count = 20 };
                var after = variables[0];
                variables[0] = given;
                next();
                return new object[] { ((Counter)before).Count, ((Counter)after).Count, ((Counter)given).Count, ((Counter)variables[0]).Count };
            }
            public static object SeveralNullableArguments()
            {
                Expression<Func<Order, int?, Named?, double?, string>> describe = (o, c, n, r) => o.Describe(c, "x", n, r);
                var run = describe.Compile();
                return new object[]
                {
                    run(new Order(), 4, new Named("a", 2), 1.5), run(new Order(), null, null, null), run(new Rush(), 4, null, 2.5),
                    run(new Rush(), null, new Named("b", 3), null),
                };
            }
            public static object NullableConstructorArguments()
            {
                Expression<Func<int?, decimal?, Order>> make = (n, p) => new Order(n, "t", p);
                var run = make.Compile();
                var (some, none) = (run(3, 1.25m), run(null, null));
                return new object[] { some.Number, some.Name.Value.Text, some.Price, none.Number, none.Price };
            }
            public static object NullableInitializer()
            {
                Expression<Func<int?, DateTime?, Order>> make = (n, w) => new Order
                {
                    Number = n, Name = new Named("i", 4), Price = 3.5m, When = w, Discount = null, Shade = Color.Green,
                };
                var run = make.Compile();
                var (some, none) = (run(3, new DateTime(2026, 1, 2)), run(null, null));
                return new object[] { some.Number, some.Name.Value.Number, some.Price, some.When, some.Discount, some.Shade == Color.Green, none.Number, none.When };
            }
            public static object NullableStructMembers()
            {
                Expression<Func<Order, bool>> dated = o => o.When.HasValue && o.When.Value.Year > 2000;
                Expression<Func<Order, decimal>> net = o => o.Price.Value - (o.Discount ?? 0m);
                Expression<Func<Order, string>> name = o => o.Name.HasValue ? o.Name.Value.Text : "none";
                var (order, empty) = (new Order(1, "n", 10m) { When = new DateTime(2026, 1, 2), Discount = 4m }, new Order());
                return new object[] { dated.Compile()(order), dated.Compile()(empty), net.Compile()(order), name.Compile()(order), name.Compile()(empty) };
            }
            public static object NullableFieldAssigned()
            {
                var order = new Order(1, "before", 2m);
                var target = Tree.Const(order);
                Expression Set<T>(Expression<Func<Order, T>> member, T value) =>
                    Expression.Assign(Expression.MakeMemberAccess(target, Tree.Member(member)), Tree.Const<T>(value));
                var results = new List<object>
                {
                    Tree.Run<int?>(Set<int?>(o => o.Number, 5)), order.Number, Tree.Run<int?>(Set<int?>(o => o.Number, null)), order.Number,
                    Tree.Run<Named?>(Set<Named?>(o => o.Name, new Named("after", 6))).Value.Text, order.Name.Value.Text,
                    Tree.Run<Named?>(Set<Named?>(o => o.Name, null)) == null, order.Name == null, Tree.Run<decimal?>(Set<decimal?>(o => o.Price, null)), order.Price,
                };
                return results.ToArray();
            }
            public static object NullableStaticAssigned()
            {
                var member = Expression.MakeMemberAccess(null, ((MemberExpression)((Expression<Func<long?>>)(() => Order.Total)).Body).Member);
                Tree.Run<long?>(Expression.Assign(member, Tree.Const<long?>(1L << 40)));
                var first = Order.Total;
                Tree.Run<long?>(Expression.Assign(member, Tree.Const<long?>(null)));
                return new object[] { first, Order.Total };
            }
            public static object NullableConstants() => new object[]
            {
                Tree.Run<int?>(Expression.Constant(5, typeof(int?))), Tree.Run<Color?>(Expression.Constant(Color.Green, typeof(Color?))) == Color.Green,
                Tree.Run<bool>(Expression.Equal(Expression.Constant(5, typeof(int?)), Expression.Constant(5, typeof(int?)))),
            };
            public static object NullableConstantOfAnotherType() => Tree.Run<int?>(Expression.Constant(5L, typeof(int?)));
            public static object NullableResult()
            {
                Expression<Func<int, int?>> give = v => Give(v);
                var run = give.Compile();
                return new object[] { run(3), run(-3) };
            }
            public static int? Give(int value) => value > 0 ? value : null;
        """;
}
