// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Trees that invoke a delegate a node gives, as f(x) and as f.Invoke(x), from each place C# can write one.
public sealed class ExpressionDelegateInvocationCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ADelegateRunsAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("DelegateInvocation", Cases));

    private const string Cases = """
            public struct Pair
            {
                public int Number;
                public string Text;
                public Pair(int number, string text) { Number = number; Text = text; }
                public override string ToString() => Text + Number;
            }
            public delegate Pair Join(Pair left, string text, long number);
            public delegate T Pick<T>(T first, T second, bool one);
            public sealed class Holder
            {
                public Func<int, int> Field = value => value + 100;
                public static Func<int, int> Shared = value => value + 200;
                public Func<string, string> Text { get; } = value => "<" + value + ">";
                public Func<int, int> Get(int add) => value => value + add;
                public static Pick<T> Picker<T>() => (first, second, one) => one ? first : second;
            }
            private static string s_trace = "";
            private static int Note(int value) { s_trace += "n" + value; return value; }

            public static object Captured()
            {
                Func<int, int> twice = value => value * 2;
                Expression<Func<int, int>> tree = x => twice(x) + 1;
                Expression<Func<int, int>> named = x => twice.Invoke(x) + 1;
                return new object[] { tree.Compile()(20), named.Compile()(20) };
            }
            public static object AParameter()
            {
                Expression<Func<Func<int, string>, int, string>> tree = (f, x) => f(x) + f.Invoke(x + 1);
                return tree.Compile()(value => "[" + value + "]", 4);
            }
            public static object FieldsAndProperties()
            {
                var holder = new Holder();
                Expression<Func<int, int>> field = x => holder.Field(x);
                Expression<Func<int, int>> shared = x => Holder.Shared(x);
                Expression<Func<string, string>> property = x => holder.Text(x);
                return new object[] { field.Compile()(1), shared.Compile()(1), property.Compile()("a") };
            }
            public static object Results()
            {
                var holder = new Holder();
                Func<int, Func<int, int>> add = left => right => left + right;
                Func<int, int>[] list = { value => value - 1, value => value - 2 };
                Expression<Func<int, int>> call = x => holder.Get(7)(x);
                Expression<Func<int, int>> curried = x => add(x)(3);
                Expression<Func<int, int, int>> element = (x, at) => list[at](x);
                return new object[] { call.Compile()(1), curried.Compile()(1), element.Compile()(10, 0), element.Compile()(10, 1) };
            }
            public static object Chosen()
            {
                Func<int, int> first = value => value + 1, second = value => value + 2, none = null;
                Expression<Func<bool, int, int>> condition = (one, x) => (one ? first : second)(x);
                Expression<Func<int, int>> coalesce = x => (none ?? second)(x);
                Expression<Func<object, int, int>> cast = (f, x) => ((Func<int, int>)f)(x);
                Expression<Func<object, int, int>> asCast = (f, x) => (f as Func<int, int>)(x);
                return new object[]
                {
                    condition.Compile()(true, 5), condition.Compile()(false, 5), coalesce.Compile()(5), cast.Compile()(first, 5), asCast.Compile()(second, 5),
                };
            }
            public static object ANestedLambda()
            {
                Func<int, int> twice = value => value * 2;
                Expression<Func<int, Func<int, int>>> tree = x => y => twice(x) + twice(y);
                return tree.Compile()(3)(4);
            }
            public static object Structs()
            {
                Join join = (left, text, number) => new Pair(left.Number + (int)number, left.Text + text);
                Expression<Func<Pair, Pair>> tree = pair => join(join(pair, "b", 2), "c", 30L);
                return tree.Compile()(new Pair(1, "a")).ToString();
            }
            public static object Nullables()
            {
                Func<int?, Pair?, int?> sum = (left, right) => left + right?.Number;
                Func<Pair?, Pair?> same = pair => pair;
                Expression<Func<int?, Pair?, int?>> tree = (left, right) => sum(left, right);
                Expression<Func<Pair?, Pair?>> structure = pair => same(pair);
                var run = tree.Compile();
                return new object[]
                {
                    run(1, new Pair(2, "x")), run(null, new Pair(2, "x")), run(1, null), structure.Compile()(new Pair(3, "y"))?.ToString(), structure.Compile()(null) is null,
                };
            }
            public static object Generic()
            {
                return new object[] { Picked(1, 2), Picked("a", "b"), Picked(new Pair(1, "a"), new Pair(2, "b")).ToString() };
            }
            private static T Picked<T>(T first, T second)
            {
                var pick = Holder.Picker<T>();
                Expression<Func<T, T, bool, T>> tree = (left, right, one) => pick(left, right, one);
                Expression<Func<T, T, bool, T>> named = (left, right, one) => pick.Invoke(left, right, one);
                return tree.Compile()(first, named.Compile()(first, second, false), false);
            }
            public static object NoResult()
            {
                s_trace = "";
                Action<int> note = value => Note(value);
                Action none = () => Note(9);
                Expression<Action<int>> tree = x => note(x);
                Expression<Action> empty = () => none();
                Expression<Action> named = () => none.Invoke();
                tree.Compile()(5);
                empty.Compile()();
                named.Compile()();
                return s_trace;
            }
            public static object ADroppedResult()
            {
                s_trace = "";
                Func<int, int> note = Note;
                Expression<Action<int>> tree = x => note(x);
                tree.Compile()(6);
                return s_trace;
            }
            public static object ACombinedDelegateRunsEach()
            {
                s_trace = "";
                Func<int, int> note = Note;
                note += value => Note(value * 10);
                Expression<Func<int, int>> tree = x => note(x);
                return new object[] { tree.Compile()(2), s_trace };
            }
            public static object ArgumentsRunInOrder()
            {
                s_trace = "";
                Func<int, int, int> less = (left, right) => left - right;
                Expression<Func<int, int>> tree = x => less(Note(x), Note(x + 1));
                return new object[] { tree.Compile()(1), s_trace };
            }
            public static object AnExceptionIsItsOwn()
            {
                Func<int, int> fail = value => throw new InvalidOperationException("no " + value);
                Expression<Func<int, int>> tree = x => fail(x);
                try { return tree.Compile()(3); }
                catch (InvalidOperationException exception) { return exception.Message; }
            }
            public static object ANullDelegate()
            {
                Func<int, int> none = null;
                Expression<Func<int, int>> tree = x => none(x);
                Expression<Func<int, int>> named = x => none.Invoke(x);
                var caught = "";
                try { tree.Compile()(3); } catch (NullReferenceException) { caught += "a"; }
                try { named.Compile()(3); } catch (NullReferenceException) { caught += "b"; }
                return caught;
            }
            public static object TheNodes()
            {
                Expression<Func<Func<int, string>, int, string>> tree = (f, x) => f(x);
                Expression<Func<Func<int, string>, int, string>> named = (f, x) => f.Invoke(x);
                var invocation = (InvocationExpression)tree.Body;
                var call = (MethodCallExpression)named.Body;
                return new object[]
                {
                    tree.ToString(), named.ToString(), invocation.NodeType.ToString(), invocation.Type == typeof(string), invocation.Arguments.Count,
                    call.Method.Name, call.Method.DeclaringType == typeof(Func<int, string>), call.Method.ReturnType == typeof(string),
                    call.Method.IsStatic, call.Method.IsVirtual, call.Method.GetParameters().Length, call.Method.GetParameters()[0].ParameterType == typeof(int),
                };
            }
            private sealed class Rename : ExpressionVisitor
            {
                public ParameterExpression From, To;
                protected override Expression VisitParameter(ParameterExpression node) => node == From ? To : node;
            }
            public static object AVisitorMakesTheNodeAgain()
            {
                Expression<Func<Func<int, string>, int, string>> tree = (f, x) => f(x);
                var other = Expression.Parameter(typeof(int), "y");
                var body = new Rename { From = tree.Parameters[1], To = other }.Visit(tree.Body);
                var again = Expression.Lambda<Func<Func<int, string>, int, string>>(body, tree.Parameters[0], other);
                return new object[] { again.ToString(), again.Compile()(value => "v" + value, 8) };
            }
            public static object ByHand()
            {
                Func<int, int> twice = value => value * 2;
                var x = Expression.Parameter(typeof(int), "x");
                var tree = Expression.Lambda<Func<int, int>>(Expression.Invoke(Expression.Constant(twice, typeof(Func<int, int>)), x), x);
                return tree.Compile()(21);
            }
    """;
}
