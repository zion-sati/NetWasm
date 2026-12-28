// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Trees that turn a method group into a delegate, which C# builds as a call of MethodInfo.CreateDelegate.
public sealed class ExpressionMethodGroupCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ADelegateOfAMethodRunsAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("MethodGroup", Cases));

    private const string Cases = """
            public class Animal
            {
                public string Name = "animal";
                public virtual string Speak(int times) => Name + times;
                public string Plain(int times) => "plain" + times;
                public event Func<int, string> Spoken;
                public bool Listen(Func<int, string> handler) { Spoken += handler; return true; }
                public bool Leave(Func<int, string> handler) { Spoken -= handler; return Spoken is null; }
            }
            public sealed class Dog : Animal { public override string Speak(int times) => "dog" + times; }
            public struct Point
            {
                public int X;
                public Point(int x) { X = x; }
                public int Add(int value) => X + value;
                public override string ToString() => "p" + X;
            }
            private static int Twice(int value) => value * 2;
            private static T Same<T>(T value) => value;
            private static string Text(object value) => "t" + value;
            private static int? Half(int? value) => value / 2;
            private static Point Move(Point point, long by) => new Point(point.X + (int)by);
            private static void Note(int value) => s_trace += "n" + value;
            private static int Fail(int value) => throw new InvalidOperationException("no " + value);
            private static string s_trace = "";
            public static string Append(this string text, int value) => text + value;
            public static int Apply(Func<int, int> run, int value) => run(value);
            public static string Say(Func<int, string> run, int value) => run(value);
            public static object Boxed(Func<string, object> run, string value) => run(value);
            public static T Run<T>(Func<T, T> run, T value) => run(value);
            public static void Do(Action<int> run, int value) => run(value);

            public static object Static()
            {
                Expression<Func<int, int>> tree = x => Apply(Twice, x);
                return tree.Compile()(21);
            }
            public static object Instance()
            {
                var animal = new Animal();
                Expression<Func<int, string>> tree = x => Say(animal.Plain, x);
                return tree.Compile()(1);
            }
            public static object Virtual()
            {
                Animal dog = new Dog();
                Expression<Func<Animal, int, string>> tree = (animal, x) => Say(animal.Speak, x);
                var run = tree.Compile();
                return new object[] { run(dog, 1), run(new Animal(), 2) };
            }
            public static object OfAStruct()
            {
                Expression<Func<Point, int, int>> tree = (point, x) => Apply(point.Add, x);
                return tree.Compile()(new Point(3), 4);
            }
            public static object Generic()
            {
                Expression<Func<int, int>> number = x => Run(Same<int>, x);
                Expression<Func<string, string>> text = x => Run(Same<string>, x);
                Expression<Func<Point, Point>> structure = x => Run(Same<Point>, x);
                return new object[] { number.Compile()(5), text.Compile()("a"), structure.Compile()(new Point(2)).ToString() };
            }
            public static object Variance()
            {
                Expression<Func<string, object>> tree = x => Boxed(Text, x);
                return tree.Compile()("a");
            }
            public static object Nullable()
            {
                Expression<Func<int?, int?>> tree = x => Run<int?>(Half, x);
                return new object[] { tree.Compile()(9), tree.Compile()(null) is null };
            }
            public static object Structs()
            {
                Expression<Func<Func<Point, long, Point>>> tree = () => Move;
                return tree.Compile()()(new Point(1), 5L).ToString();
            }
            public static object NoResult()
            {
                s_trace = "";
                Expression<Action<int>> tree = x => Do(Note, x);
                tree.Compile()(7);
                return s_trace;
            }
            public static object AnExtensionMethod()
            {
                Expression<Func<string, int, string>> tree = (text, x) => Say(text.Append, x);
                return tree.Compile()("a", 3);
            }
            public static object InLinq()
            {
                var list = new List<int> { 1, 2, 3 };
                Expression<Func<List<int>, int>> tree = items => System.Linq.Enumerable.Sum(System.Linq.Enumerable.Select(items, Twice));
                return tree.Compile()(list);
            }
            public static object AnotherDelegatesInvoke()
            {
                Func<int, int> twice = value => value * 2;
                Expression<Func<int, int>> tree = x => Apply(twice.Invoke, x);
                return tree.Compile()(8);
            }
            public static object AnExceptionIsItsOwn()
            {
                Expression<Func<int, int>> tree = x => Apply(Fail, x);
                try { return tree.Compile()(3); }
                catch (InvalidOperationException exception) { return exception.Message; }
            }
            public static object TargetAndEquality()
            {
                var animal = new Animal();
                Expression<Func<Animal, Func<int, string>>> tree = a => a.Plain;
                var run = tree.Compile();
                Func<int, string> one = run(animal), two = run(animal), other = run(new Animal());
                Expression<Func<Func<int, int>>> shared = () => Twice;
                var fixedRun = shared.Compile();
                return new object[]
                {
                    ReferenceEquals(one.Target, animal), one == two, one.Equals(two), one.GetHashCode() == two.GetHashCode(), one == other,
                    fixedRun() == fixedRun(), fixedRun().Target is null, one.GetType() == typeof(Func<int, string>),
                };
            }
            public static object AnEventForgetsItsHandler()
            {
                var animal = new Animal();
                Expression<Func<Animal, bool>> listen = a => a.Listen(a.Plain), leave = a => a.Leave(a.Plain);
                return new object[] { listen.Compile()(animal), leave.Compile()(animal) };
            }
            // .NET runs the method with a null `this`; here the tree says that it can't.
            public static object ANullTarget()
            {
                Expression<Func<Animal, int, string>> tree = (animal, x) => Say(animal.Plain, x);
                try { return tree.Compile()(null, 1); }
                catch (PlatformNotSupportedException) { return "plain1"; }
            }
            public static object AnExtensionMethodOfNull()
            {
                Expression<Func<string, int, string>> tree = (text, x) => Say(text.Append, x);
                return tree.Compile()(null, 3);
            }
            public static object TheNode()
            {
                Expression<Func<Func<int, int>>> tree = () => Twice;
                var convert = (UnaryExpression)tree.Body;
                var call = (MethodCallExpression)convert.Operand;
                return new object[]
                {
                    convert.NodeType.ToString(), convert.Type == typeof(Func<int, int>), call.Method.Name, call.Method.ReturnType == typeof(Delegate),
                    call.Method.DeclaringType == typeof(System.Reflection.MethodInfo), call.Method.GetParameters().Length, call.Arguments.Count, call.Arguments[0].Type == typeof(Type),
                };
            }
    """;
}
