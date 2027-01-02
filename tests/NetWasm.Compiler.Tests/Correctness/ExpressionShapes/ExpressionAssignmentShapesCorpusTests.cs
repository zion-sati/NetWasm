// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Assignments and initializers: fields and properties of a nullable type, struct members set through a nested binding,
// indexers, and the targets the factories refuse.
public sealed class ExpressionAssignmentShapesCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AssignmentsAndBindingsRunAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("Assignments", Cases));

    private const string Cases = """
            public struct Point { public int X; public int Y { get; set; } public List<int> Items; public Inner Deep; }
            public struct Inner { public int Z; public string Name; }
            public struct Holder { public int? Count; }
            public sealed class Item
            {
                public int? Count;
                public static int? Shared;
                public int? Wide { get; set; }
                public readonly int Fixed = 3;
                public const int Constant = 4;
                public Point Place;
                public Point Position { get; set; }
                public List<int> Values = new() { 1 };
                public int[] Cells = new int[4];
                public int this[int index] { get => Cells[index]; set { Log.Step(index); Cells[index] = value; } }
                public string this[string key, int more] { get => key + more; set => Cells[more] = key.Length + value.Length; }
            }
            private static MemberInfo Of<T>(Expression<Func<Item, T>> read) => Tree.Member(read);
            private static Item Assign(string kind, MemberInfo member, Expression value)
            {
                var item = new Item();
                Log.Result(Expression.Lambda<Func<object>>(Expression.Convert(
                    Expression.Assign(Expression.MakeMemberAccess(Tree.Const(item), member), value), typeof(object))).Compile()());
                return item;
            }

            public static object NullableField() => Assign("", Of(i => i.Count), Tree.Const<int?>(5)).Count;
            public static object NullableFieldNull() => Assign("", Of(i => i.Count), Tree.Const<int?>(null)).Count;
            public static object NullableFieldOfNullReceiver() =>
                Tree.Run<int?>(Expression.Assign(Expression.MakeMemberAccess(Tree.Const<Item>(null), Of(i => i.Count)), Tree.Const<int?>(1)));
            public static object NullableStatic()
            {
                var member = ((MemberExpression)((Expression<Func<int?>>)(() => Item.Shared)).Body).Member;
                Tree.Do(Expression.Assign(Expression.MakeMemberAccess(null, member), Tree.Const<int?>(6)));
                var set = Item.Shared;
                Tree.Do(Expression.Assign(Expression.MakeMemberAccess(null, member), Tree.Const<int?>(null)));
                return new object[] { set, Item.Shared };
            }
            public static object NullableProperty() => Assign("", Of(i => i.Wide), Tree.Const<int?>(5)).Wide;
            public static object NullablePropertyNull() => Assign("", Of(i => i.Wide), Tree.Const<int?>(null)).Wide;
            public static object NullableFieldOfStruct()
            {
                var holder = Tree.Var<Holder>();
                var member = Tree.Member<Holder, int?>(h => h.Count);
                return Tree.Run<int?>(Expression.Block([holder],
                    Expression.Assign(Expression.MakeMemberAccess(holder, member), Tree.Const<int?>(8)), Expression.MakeMemberAccess(holder, member)));
            }
            public static object NullableInitializer()
            {
                Expression<Func<int?, Item>> make = v => new Item { Count = v, Wide = v };
                var run = make.Compile();
                var set = run(5);
                var none = run(null);
                return new object[] { set.Count, set.Wide, none.Count, none.Wide };
            }
            public static object ReadOnlyField() => Assign("", Of(i => i.Fixed), Tree.Const(5)).Fixed;

            public static object NestedStructField()
            {
                Expression<Func<Item>> make = () => new Item { Place = { X = 3, Y = 4 } };
                var item = make.Compile()();
                return new object[] { item.Place.X, item.Place.Y };
            }
            public static object NestedStructDeep()
            {
                Expression<Func<int, Item>> make = n => new Item { Place = { X = n, Deep = { Z = n + 1, Name = "n" } } };
                var item = make.Compile()(3);
                return new object[] { item.Place.X, item.Place.Deep.Z, item.Place.Deep.Name };
            }
            public static object NestedStructProperty()
            {
                var bind = Expression.MemberBind(Of(i => i.Position), Expression.Bind(Tree.Member<Point, int>(p => p.X), Tree.Const(1)));
                var made = Expression.MemberInit(Expression.New(typeof(Item)), bind);
                return Tree.Run<Item>(made).Position.X;
            }
            public static object NestedStructListOfNull()
            {
                Expression<Func<Item>> make = () => new Item { Place = { Items = { 1, 2 } } };
                return make.Compile()().Place.Items.Count;
            }
            public static object NestedStructInStruct()
            {
                Expression<Func<int, Point>> make = n => new Point { X = n, Deep = { Z = 5 } };
                var point = make.Compile()(2);
                return new object[] { point.X, point.Deep.Z };
            }
            public static object NestedStructMakesNewEachTime()
            {
                Expression<Func<int, Item>> make = n => new Item { Place = { X = n } };
                var run = make.Compile();
                var first = run(1);
                var second = run(2);
                return new object[] { first.Place.X, second.Place.X };
            }

            public struct Bag : System.Collections.IEnumerable
            {
                public int Sum;
                public void Add(int value) { Log.Step(value); Sum += value; }
                public System.Collections.IEnumerator GetEnumerator() => new int[] { Sum }.GetEnumerator();
            }
            public sealed class Carrier { public Bag Field; public Bag Property { get; set; } public readonly Bag Fixed; }
            private static MemberInfo OfCarrier(Expression<Func<Carrier, Bag>> read) => Tree.Member(read);
            private static readonly MethodInfo AddToBag =
                ((MethodCallExpression)((Expression<Action<Bag>>)(b => b.Add(0))).Body).Method;
            private static Carrier Fill(MemberInfo member) => Tree.Run<Carrier>(Expression.MemberInit(Expression.New(typeof(Carrier)),
                Expression.ListBind(member, Expression.ElementInit(AddToBag, Tree.Const(3)), Expression.ElementInit(AddToBag, Tree.Const(4)))));
            public static object ListOfStructField() => Fill(OfCarrier(c => c.Field)).Field.Sum;
            public static object ListOfReadOnlyStructField() => Fill(OfCarrier(c => c.Fixed)).Fixed.Sum;
            public static object ListOfStructProperty() => Fill(OfCarrier(c => c.Property)).Property.Sum;

            // A constant's box may be held outside the tree too, whose code can change it through an interface.
            public interface ITurn { void Turn(); }
            public struct Wheel : ITurn { public int Turns; public void Turn() => Turns++; }
            public static int Turn(object wheel) { ((ITurn)wheel).Turn(); return 0; }
            private static readonly MethodInfo TurnMethod = Tree.Method(() => Turn(null));
            public static object ConstantChangedOutside()
            {
                object held = new Wheel();
                var turn = Expression.Call(TurnMethod, Tree.Const<object>(held));
                var (first, second) = (Tree.Var<Wheel>(), Tree.Var<Wheel>());
                var read = Expression.Constant(held, typeof(Wheel));
                var pair = Tree.Run<Wheel[]>(Expression.Block([first, second],
                    Expression.Assign(first, read), turn,
                    Expression.Assign(second, read), turn,
                    Expression.NewArrayInit(typeof(Wheel), first, second)));
                return new object[] { pair[0].Turns, pair[1].Turns };
            }

            // A quoted tree reads the variables around it through their boxes, as fields of the variables' types.
            private static Expression<T> Quote<T, V>(ParameterExpression variable, V value, Expression body) =>
                Expression.Lambda<Func<Expression<T>>>(Expression.Block([variable], Expression.Assign(variable, Tree.Const<V>(value)),
                    Expression.Quote(Expression.Lambda<T>(body)))).Compile()();
            public static object QuotedVariableAssigned()
            {
                var number = Tree.Var<int>();
                var tree = Quote<Func<int>, int>(number, 3, Expression.Assign(number, Expression.Add(number, Tree.Const(4))));
                var left = ((BinaryExpression)tree.Body).Left;
                var run = tree.Compile();
                return new object[] { left.NodeType == ExpressionType.MemberAccess, left.Type == typeof(int), run(), run() };
            }
            private static readonly MethodInfo TurnOnce =
                ((MethodCallExpression)((Expression<Action<Wheel>>)(w => w.Turn())).Body).Method;
            private static readonly MemberInfo Turns = Tree.Member<Wheel, int>(w => w.Turns);
            public static object QuotedStructChanged()
            {
                var (wheel, before) = (Tree.Var<Wheel>(), Tree.Var<Wheel>());
                var tree = Quote<Func<int>, Wheel>(wheel, new Wheel { Turns = 4 }, Expression.Block([before], Expression.Assign(before, wheel),
                    Expression.Call(wheel, TurnOnce), Expression.Add(Expression.Multiply(Expression.MakeMemberAccess(before, Turns), Tree.Const(100)),
                        Expression.MakeMemberAccess(wheel, Turns))));
                var run = tree.Compile();
                return new object[] { run(), run() };
            }
            public static object QuotedStructAssigned()
            {
                var (wheel, other) = (Tree.Var<Wheel>(), Tree.Var<Wheel>());
                var tree = Quote<Func<int>, Wheel>(wheel, new Wheel { Turns = 4 }, Expression.Block([other],
                    Expression.Assign(other, Expression.Assign(wheel, Tree.Const(new Wheel { Turns = 7 }))),
                    Expression.Call(wheel, TurnOnce), Expression.Add(Expression.Multiply(Expression.MakeMemberAccess(other, Turns), Tree.Const(100)),
                        Expression.MakeMemberAccess(wheel, Turns))));
                return tree.Compile()();
            }
            private sealed class NewConstants : ExpressionVisitor
            {
                protected override Expression VisitConstant(ConstantExpression node) => Expression.Constant(node.Value, node.Type);
            }
            public static object QuotedVariableVisited()
            {
                var number = Tree.Var<int>();
                var tree = Quote<Func<int>, int>(number, 3, Expression.Add(number, Tree.Const(4)));
                return ((Expression<Func<int>>)new NewConstants().Visit(tree)).Compile()();
            }

            public static object ArrayElement()
            {
                var array = Tree.Var<int[]>();
                return Tree.Run<int>(Expression.Block([array], Expression.Assign(array, Expression.NewArrayInit(typeof(int), Tree.Const(1), Tree.Const(2))),
                    Expression.Assign(Expression.ArrayAccess(array, Tree.Const(1)), Tree.Const(9)), Expression.ArrayIndex(array, Tree.Const(1))));
            }
        """;
}
