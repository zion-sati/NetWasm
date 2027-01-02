// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// A nullable whose struct changes itself in ToString, Equals or GetHashCode: the call changes the variable, field or array
// element it runs on, and no copy of it.
public sealed class ExpressionChangedNullableCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ACallChangesTheNullableItRunsOnAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("ChangedNullables", Cases));

    // No tree here has another member of the struct, so these calls alone must keep the interpreter's copies in the program.
    [Fact]
    public void ACallOnANullableAloneKeepsTheCopies() => runner.Run(ExpressionShapesFixture.Create("ChangedNullablesAlone", Alone));

    private const string Cases = """
            public interface IRename { void Rename(string name); }
            // Object's methods and a getter change the struct they run on.
            public struct Counter
            {
                public int N;
                public Counter(int n) { N = n; }
                public int Next { get { N++; return N; } }
                public override string ToString() { N++; return "t" + N; }
                public override bool Equals(object other) { N += 10; return other is null; }
                public override int GetHashCode() { N += 100; return N; }
            }
            public struct Named : IRename
            {
                public static Action During;
                public string Name;
                public void Rename(string name) => Name = name;
                public override string ToString() { During(); return Name; }
            }
            public class Holder
            {
                public Counter? Field = new Counter(1);
                public Counter Plain = new Counter(1);
                public readonly Counter? Fixed = new Counter(1);
                public static Counter? Shared;
                public Counter? Property { get; set; } = new Counter(1);
            }
            public struct Outer { public Counter? Inner; public int Tag; }
            private static MethodInfo Called<T, R>(Expression<Func<T, R>> call) => ((MethodCallExpression)call.Body).Method;
            private static readonly MethodInfo Text = Called<Counter?, string>(value => value.ToString());
            private static readonly MethodInfo Hash = Called<Counter?, int>(value => value.GetHashCode());
            private static readonly MethodInfo Same = Called<Counter?, bool>(value => value.Equals(null));
            private static readonly MethodInfo PlainText = Called<Counter, string>(value => value.ToString());
            private static readonly MethodInfo TakeMethod = Tree.Method(() => Take(null));
            private static readonly MethodInfo TakeObjectMethod = Tree.Method(() => TakeObject(null));
            private static readonly MethodInfo TwiceMethod = Tree.Method(() => Twice(null));
            public static string Twice(Func<string> call) => call() + call();
            public static string Take(Counter? counter) => counter.ToString() + counter.ToString();
            public static string TakeObject(object counter) => counter.ToString() + counter.ToString();
            private static readonly Expression<Func<Counter, int>> NextOf = counter => counter.Next;
            private static Expression Next(Expression counter) => Expression.Property(counter, (PropertyInfo)((MemberExpression)NextOf.Body).Member);
            // Expression.Field takes no name on NetWasm.
            private static readonly FieldInfo N = (FieldInfo)Tree.Member<Counter, int>(counter => counter.N);
            private static readonly FieldInfo Inner = (FieldInfo)Tree.Member<Outer, Counter?>(outer => outer.Inner);
            private static readonly FieldInfo Field = (FieldInfo)Tree.Member<Holder, Counter?>(holder => holder.Field);
            private static readonly Expression<Func<int, Counter>> MakeOf = n => new Counter(n);
            private static readonly ConstructorInfo Make = ((NewExpression)MakeOf.Body).Constructor;
            private static ParameterExpression Var(string name) => Expression.Variable(typeof(Counter?), name);
            private static Expression Say(Expression counter) => Expression.Call(counter, Text);
            private static Expression All(params Expression[] items) =>
                Expression.NewArrayInit(typeof(object), Array.ConvertAll(items, item => (Expression)Expression.Convert(item, typeof(object))));
            private static Expression Number(Expression counter) => Expression.Field(Expression.Convert(counter, typeof(Counter)), N);
            private static object[] Run(ParameterExpression[] variables, params Expression[] body) =>
                Expression.Lambda<Func<object[]>>(Expression.Block(variables, body)).Compile()();
            private static Expression Set(ParameterExpression variable, int n) =>
                Expression.Assign(variable, Expression.Convert(Expression.New(Make, Expression.Constant(n)), typeof(Counter?)));

            public static object ACopiedVariable()
            {
                var (v, b) = (Var("v"), Var("b"));
                return Run([v, b], Set(v, 1), Expression.Assign(b, v), Say(v), Say(v), All(Number(b), Number(v)));
            }
            public static object EqualsAndGetHashCode()
            {
                var (v, b) = (Var("v"), Var("b"));
                return Run([v, b], Set(v, 1), Expression.Assign(b, v), Expression.Call(v, Same, Expression.Constant(null)), Expression.Call(v, Hash), All(Number(b), Number(v)));
            }
            public static object AConstantRunTwice()
            {
                object box = new Counter(1);
                var run = Expression.Lambda<Func<string>>(Say(Expression.Constant(box, typeof(Counter?)))).Compile();
                return new object[] { run(), run(), ((Counter)box).N };
            }
            public static object APlainConstantRunTwice()
            {
                object box = new Counter(1);
                var run = Expression.Lambda<Func<string>>(Expression.Call(Expression.Constant(box, typeof(Counter)), PlainText)).Compile();
                return new object[] { run(), run(), ((Counter)box).N };
            }
            public static object AConstantRenamedDuringItsCall()
            {
                object box = new Named { Name = "old" };
                Named.During = () => ((IRename)box).Rename("new");
                var run = Expression.Lambda<Func<string>>(Expression.Call(Expression.Constant(box, typeof(Named?)), Called<Named?, string>(value => value.ToString()))).Compile();
                return new object[] { run(), run(), ((Named)box).Name };
            }
            public static object AnArgument()
            {
                var v = Var("v");
                return Run([v], Set(v, 1), All(Expression.Call(TakeMethod, v), Expression.Call(TakeObjectMethod, Expression.Convert(v, typeof(object))), Number(v), Say(v), Number(v)));
            }
            public static object AParameterCalledTwice()
            {
                Expression<Func<Counter?, string>> tree = value => value.ToString() + value.ToString() + value.Value.N;
                Counter? given = new Counter(1);
                var run = tree.Compile();
                return new object[] { run(given), run(given), given.Value.N };
            }
            public static object InAClosure()
            {
                var (v, b) = (Var("v"), Var("b"));
                var inner = Expression.Lambda<Func<string>>(Say(v));
                return Run([v, b], Set(v, 1), Expression.Assign(b, v), Expression.Call(TwiceMethod, inner), All(Number(b), Number(v)));
            }
            public static object ACapturedVariableOfCSharp()
            {
                Counter? counter = new Counter(1);
                Expression<Func<string>> tree = () => counter.ToString() + counter.ToString();
                return new object[] { tree.Compile()(), counter.Value.N };
            }
            public static object AnArrayElement()
            {
                var counters = new Counter?[] { new Counter(1), null };
                Expression<Func<Counter?[], int, string>> tree = (array, at) => array[at].ToString() + array[at].ToString();
                var run = tree.Compile();
                return new object[] { run(counters, 0), run(counters, 1), counters[0].Value.N, counters[1] is null };
            }
            public static object AnArrayAccess()
            {
                var counters = new Counter?[] { new Counter(1) };
                var array = Expression.Parameter(typeof(Counter?[]), "array");
                var element = Expression.ArrayAccess(array, Expression.Constant(0));
                var texts = Expression.Lambda<Func<Counter?[], object[]>>(All(Say(element), Say(element)), array).Compile()(counters);
                return new object[] { texts, counters[0].Value.N };
            }
            public static object ANewArrayTakesACopy()
            {
                var (v, array) = (Var("v"), Expression.Variable(typeof(Counter?[]), "array"));
                return Run([v, array], Set(v, 1), Expression.Assign(array, Expression.NewArrayInit(typeof(Counter?), v, v)), Say(v),
                    Say(Expression.ArrayAccess(array, Expression.Constant(0))),
                    All(Number(v), Number(Expression.ArrayAccess(array, Expression.Constant(0))), Number(Expression.ArrayAccess(array, Expression.Constant(1)))));
            }
            public static object AField()
            {
                var holder = new Holder();
                Expression<Func<Holder, string>> tree = h => h.Field.ToString() + h.Field.ToString();
                return new object[] { tree.Compile()(holder), holder.Field.Value.N };
            }
            public static object APlainField()
            {
                var holder = new Holder();
                Expression<Func<Holder, string>> tree = h => h.Plain.ToString() + h.Plain.ToString();
                return new object[] { tree.Compile()(holder), holder.Plain.N };
            }
            public static object AReadOnlyField()
            {
                var holder = new Holder();
                Expression<Func<Holder, string>> tree = h => h.Fixed.ToString() + h.Fixed.ToString();
                return new object[] { tree.Compile()(holder), holder.Fixed.Value.N };
            }
            public static object AStaticField()
            {
                Holder.Shared = new Counter(1);
                Expression<Func<string>> tree = () => Holder.Shared.ToString() + Holder.Shared.ToString();
                return new object[] { tree.Compile()(), Holder.Shared.Value.N };
            }
            public static object AFieldWithoutAValue()
            {
                var holder = new Holder { Field = null };
                Expression<Func<Holder, string>> tree = h => h.Field.ToString() + "|" + h.Field.GetHashCode() + "|" + h.Field.Equals(null);
                return new object[] { tree.Compile()(holder), holder.Field is null };
            }
            public static object AFieldComparedAndHashed()
            {
                var holder = new Holder();
                Expression<Func<Holder, string>> tree = h => h.Field.Equals(null) + "|" + h.Field.GetHashCode();
                return new object[] { tree.Compile()(holder), holder.Field.Value.N };
            }
            public static object AFieldOfAStructVariable()
            {
                var outer = Expression.Variable(typeof(Outer), "outer");
                var (inner, b) = (Expression.Field(outer, Inner), Var("b"));
                return Run([outer, b], Set(b, 1), Expression.Assign(inner, b), Say(inner), Say(inner), All(Number(inner), Number(b)));
            }
            public static object AFieldTakesACopy()
            {
                var (v, holder) = (Var("v"), Expression.Variable(typeof(Holder), "holder"));
                return Run([v, holder], Set(v, 5), Expression.Assign(holder, Expression.New(typeof(Holder))), Expression.Assign(Expression.Field(holder, Field), v),
                    Say(v), All(Number(v), Number(Expression.Field(holder, Field))));
            }
            public static object AProperty()
            {
                var holder = new Holder();
                Expression<Func<Holder, string>> tree = h => h.Property.ToString() + h.Property.ToString();
                return new object[] { tree.Compile()(holder), holder.Property.Value.N };
            }
            public static object ACoalescedVariable()
            {
                var (v, w) = (Var("v"), Var("w"));
                return Run([v, w], Set(v, 1), Set(w, 50), Say(Expression.Coalesce(v, w)), Say(Expression.Coalesce(Expression.Default(typeof(Counter?)), w)), All(Number(v), Number(w)));
            }
            public static object ACoalesceToTheValue()
            {
                Expression<Func<Counter?, Counter, string>> tree = (value, other) => (value ?? other).ToString() + value.ToString();
                return new object[] { tree.Compile()(new Counter(1), new Counter(50)), tree.Compile()(null, new Counter(50)) };
            }
            public static object AConditionalVariable()
            {
                var (v, w) = (Var("v"), Var("w"));
                return Run([v, w], Set(v, 1), Set(w, 50), Say(Expression.Condition(Expression.Constant(true), v, w)), Say(Expression.Condition(Expression.Constant(false), v, w)), All(Number(v), Number(w)));
            }
            public static object TheValue()
            {
                Expression<Func<Counter?, string>> tree = value => value.Value.ToString() + value.GetValueOrDefault().ToString() + value.Value.Next + value.ToString();
                return tree.Compile()(new Counter(1));
            }
            public static object ConversionsToAndFromTheValue()
            {
                Expression<Func<Counter?, Counter, string>> tree = (value, plain) =>
                    ((Counter)value).ToString() + ((Counter?)plain).ToString() + value.ToString() + plain.ToString();
                return tree.Compile()(new Counter(1), new Counter(50));
            }
            public static object TheResultOfAnAssignment()
            {
                var (v, b) = (Var("v"), Var("b"));
                return Run([v, b], Set(v, 1), Say(Expression.Assign(b, v)), All(Number(b), Number(v)));
            }
            public static object ABoxedVariable()
            {
                var (v, box) = (Var("v"), Expression.Variable(typeof(object), "box"));
                return Run([v, box], Set(v, 1), Expression.Assign(box, Expression.Convert(v, typeof(object))), Say(v),
                    Say(Expression.TypeAs(box, typeof(Counter?))), Say(Expression.Convert(box, typeof(Counter?))), All(Number(v), Number(Expression.Convert(box, typeof(Counter?)))));
            }
            public static object AResultOfABlock()
            {
                var v = Var("v");
                return Run([v], Set(v, 1), Say(Expression.Block(v)), Say(Expression.Block(v)), All(Number(v)));
            }
            public static object AnArgumentThatChangesTheVariable()
            {
                var v = Var("v");
                return Run([v], Set(v, 1), All(Expression.Call(v, Same, Expression.Convert(Say(v), typeof(object))), Number(v)));
            }
            public static object AnArgumentThatReplacesTheField()
            {
                var holder = new Holder();
                Expression<Func<Holder, int>> tree = h => h.Field.GetValueOrDefault(Replace(h)).N;
                // Desktop's compiled tree reads the field after the argument (70), its interpreter before it (1).
                return new object[] { tree.Compile()(holder) is 1 or 70, holder.Field.Value.N };
            }
            public static Counter Replace(Holder holder) { holder.Field = new Counter(70); return new Counter(80); }
            public static object AGetterOfAField()
            {
                var holder = new Holder();
                Expression<Func<Holder, int>> tree = h => h.Plain.Next + h.Plain.Next;
                return new object[] { tree.Compile()(holder), holder.Plain.N };
            }
            public static object AGetterOfAnElement()
            {
                var counters = new[] { new Counter(1) };
                Expression<Func<Counter[], int>> tree = array => array[0].Next + array[0].Next;
                return new object[] { tree.Compile()(counters), counters[0].N };
            }
            public static object AGetterOfAVariable()
            {
                var v = Expression.Variable(typeof(Counter), "v");
                return Run([v], All(Next(v), Next(v), Expression.Field(v, N)));
            }
        """;

    private const string Alone = """
            public interface IRename { void Rename(string name); }
            public struct Counter { public int N; public override string ToString() { N++; return "t" + N; } }
            public struct Named : IRename
            {
                public static Action During;
                public string Name;
                public void Rename(string name) => Name = name;
                public override string ToString() { During(); return Name; }
            }
            private static MethodInfo Called<T, R>(Expression<Func<T, R>> call) => ((MethodCallExpression)call.Body).Method;
            private static readonly MethodInfo Text = Called<Counter?, string>(value => value.ToString());

            public static object ACopiedVariable()
            {
                var (v, b) = (Expression.Parameter(typeof(Counter?), "v"), Expression.Variable(typeof(Counter?), "b"));
                var run = Expression.Lambda<Func<Counter?, Counter?>>(Expression.Block(new[] { b },
                    Expression.Assign(b, v), Expression.Call(v, Text), Expression.Call(v, Text), b), v).Compile();
                return run(new Counter { N = 1 }).Value.N;
            }
            public static object AConstantRunTwice()
            {
                object box = new Counter { N = 1 };
                var run = Expression.Lambda<Func<string>>(Expression.Call(Expression.Constant(box, typeof(Counter?)), Text)).Compile();
                return new object[] { run(), run(), ((Counter)box).N };
            }
            public static object AConstantRenamedDuringItsCall()
            {
                object box = new Named { Name = "old" };
                Named.During = () => ((IRename)box).Rename("new");
                var run = Expression.Lambda<Func<string>>(Expression.Call(Expression.Constant(box, typeof(Named?)), Called<Named?, string>(value => value.ToString()))).Compile();
                return new object[] { run(), run(), ((Named)box).Name };
            }
            public static object AField()
            {
                var holder = new Holder();
                Expression<Func<Holder, string>> tree = h => h.Field.ToString() + h.Field.ToString();
                return new object[] { tree.Compile()(holder), holder.Field.Value.N };
            }
            public class Holder { public Counter? Field = new Counter { N = 1 }; }
        """;
}
