// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// new D(M).Method names M's MethodInfo when the compiler sees M (DelegateMethodRewriter): the same descriptor an
// expression lambda gets from ldtoken, per instantiation, for methods of generic types too. Any other delegate's
// Method is found by its method ID among the methods delegates can be created over, once the program reads
// Delegate.Method (DelegateMethodOfIntrinsicEmitter); the expected values are desktop .NET 11's.
public sealed class DelegateMethodCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ADelegateOfAKnownMethodNamesItsMethodInfo(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("DelegateMethodProbe", Source);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "DelegateMethodProbe.EntryPoint", "Run", [new("run", "DelegateMethodProbe.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    // Queryable's operators build their expression with new Func<...>(Operator).Method, so a custom provider
    // receives a well-formed query tree. This provider reads the tree itself (Where x > k, Select x * m, Sum).
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void QueryableBuildsTheQueryTreeACustomProviderReads(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("QueryableProbe", QueryableSource);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "QueryableProbe.EntryPoint", "Run", [new("run", "QueryableProbe.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    // A delegate's Method read where the compiler cannot see the creation: through a field typed Delegate, of a
    // lambda (its closure class's method), an instance and a virtual method (ldvirtftn: the override), a generic
    // method's instantiation and a multicast delegate (its last delegate's), each the same MethodInfo every time.
    // A compiled expression's delegate calls the runtime's interpreter, whose method it names where desktop names a
    // DynamicMethod; both return the lambda's result type. A params array parameter reports ParamArrayAttribute, as
    // Jint's binder asks of each parameter.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ADelegateNamesItsTargetsMethodInfoWhereverItIsRead(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var application = assets.CompileSource("DelegateTargetProbe", TargetSource);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, .. TestAssets.FrameworkAssemblies(assets.Root)],
            "DelegateTargetProbe.EntryPoint", "Run", [new("run", "DelegateTargetProbe.EntryPoint", "Run")], Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform@1.0.0/platform"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    private const string TargetSource = """
        using System;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Reflection;
        namespace DelegateTargetProbe;
        public class Animal
        {
            public virtual string Speak() => "...";
            public string Kind() => "animal";
        }
        public sealed class Dog : Animal
        {
            public override string Speak() => "woof";
        }
        public static class Numbers
        {
            public static int Sum(int first, params int[] rest) => first + rest.Sum();
        }
        public sealed class Registry
        {
            private Delegate? _handler;
            public void Register(Delegate handler) => _handler = handler;
            public MethodInfo Read() => _handler!.Method;
        }
        public static class EntryPoint
        {
            public static int Square(int x) => x * x;
            public static T Identity<T>(T value) => value;
            private static int Twice(int x) => 2 * x;
            // Type names need the type-symbols sidecar, which this run has no host for, so types compare by identity.
            private static bool Is(MethodInfo m, string name, Type declaringType, bool isStatic, Type returnType, params Type[] parameters) =>
                m.Name == name && m.DeclaringType == declaringType && m.IsStatic == isStatic && m.ReturnType == returnType &&
                m.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters);
            public static int Run(int input)
            {
                var checks = 0;
                var registry = new Registry();
                registry.Register(new Func<int, int>(Square));
                if (Is(registry.Read(), "Square", typeof(EntryPoint), true, typeof(int), typeof(int))) checks |= 1;
                var offset = input;
                Func<int, int> capture = x => x + offset;
                Action<string> plain = s => Console.Write(s);
                registry.Register(capture);
                var lambda = registry.Read();
                if (Is(lambda, "<Run>b__0", lambda.DeclaringType!, false, typeof(int), typeof(int)) &&
                    lambda.DeclaringType != typeof(EntryPoint) && lambda.DeclaringType!.DeclaringType == typeof(EntryPoint)) checks |= 2;
                if (Is(plain.Method, "<Run>b__4_1", plain.Method.DeclaringType!, false, typeof(void), typeof(string)) &&
                    plain.Method.DeclaringType != lambda.DeclaringType && plain.Method.DeclaringType!.DeclaringType == typeof(EntryPoint)) checks |= 4;
                Animal dog = new Dog();
                Func<string> kind = dog.Kind, speak = dog.Speak;
                if (Is(kind.Method, "Kind", typeof(Animal), false, typeof(string))) checks |= 8;
                if (Is(speak.Method, "Speak", typeof(Dog), false, typeof(string))) checks |= 16;
                Func<string, string> identity = Identity;
                if (Is(identity.Method, "Identity", typeof(EntryPoint), true, typeof(string), typeof(string)) && identity.Method.IsGenericMethod) checks |= 32;
                Func<int, int> chain = Square;
                chain += Twice;
                if (chain.Method.Name == "Twice" && chain.GetMethodInfo().Name == "Twice") checks |= 64;
                if (ReferenceEquals(registry.Read(), registry.Read()) && ReferenceEquals(kind.Method, new Func<string>(dog.Kind).Method)) checks |= 128;
                Expression<Func<int, int>> increment = x => x + 1;
                var compiled = increment.Compile();
                registry.Register(compiled);
                if (registry.Read().ReturnType == typeof(int) && compiled(1) == 2) checks |= 256;
                registry.Register(new Func<int, int[], int>(Numbers.Sum));
                var sum = registry.Read().GetParameters();
                if (sum.Length == 2 && !Attribute.IsDefined(sum[0], typeof(ParamArrayAttribute)) &&
                    Attribute.IsDefined(sum[1], typeof(ParamArrayAttribute)) && sum[1].IsDefined(typeof(ParamArrayAttribute), false) &&
                    !lambda.GetParameters()[0].IsDefined(typeof(ParamArrayAttribute))) checks |= 512;
                return checks == 1023 ? input + 1 : -checks;
            }
        }
        """;

    private const string QueryableSource = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;
        namespace QueryableProbe;
        public sealed class Query<T> : IQueryable<T>
        {
            private readonly Provider _provider;
            public Query(Provider provider, Expression? expression = null) { _provider = provider; Expression = expression ?? Expression.Constant(this); }
            public Type ElementType => typeof(T);
            public Expression Expression { get; }
            public IQueryProvider Provider => _provider;
            public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_provider.Execute(Expression)!).GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
        public sealed class Provider : IQueryProvider
        {
            private readonly int[] _data;
            public Provider(int[] data) => _data = data;
            public IQueryable CreateQuery(Expression expression) => throw new NotSupportedException();
            public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new Query<TElement>(this, expression);
            public object? Execute(Expression expression) => Evaluate(expression);
            public TResult Execute<TResult>(Expression expression) => (TResult)Evaluate(expression)!;
            private object Evaluate(Expression expression) => expression switch
            {
                ConstantExpression => _data,
                MethodCallExpression { Method.Name: "Where" } call =>
                    Sequence(call).Where(x => x > Operand(call)),
                MethodCallExpression { Method.Name: "Select" } call =>
                    Sequence(call).Select(x => x * Operand(call)),
                MethodCallExpression { Method.Name: "Sum" } call => Sequence(call).Sum(),
                _ => throw new NotSupportedException(),
            };
            private IEnumerable<int> Sequence(MethodCallExpression call) => (IEnumerable<int>)Evaluate(call.Arguments[0]);
            // The constant on the right of the quoted lambda's body: k in x > k, m in x * m.
            private static int Operand(MethodCallExpression call) =>
                (int)((ConstantExpression)((BinaryExpression)((LambdaExpression)((UnaryExpression)call.Arguments[1]).Operand).Body).Right).Value!;
        }
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var numbers = new Query<int>(new Provider([1, 2, 3, 4, 5]));
                var query = numbers.Where(x => x > 2).Select(x => x * 10);
                var checks = 0;
                if (query.Expression is MethodCallExpression { Method.Name: "Select" } select &&
                    select.Method.DeclaringType == typeof(Queryable) &&
                    select.Arguments[0] is MethodCallExpression { Method.Name: "Where", Arguments.Count: 2 }) checks++;
                if (query.Sum() == 120) checks++;
                if (query.ToList() is [30, 40, 50]) checks++;
                var strings = new Query<string>(new Provider([]));
                if (!ReferenceEquals(((MethodCallExpression)numbers.Where(x => x > 0).Expression).Method,
                    ((MethodCallExpression)strings.Where(s => s.Length > 0).Expression).Method)) checks++;
                return checks == 4 ? input + 1 : -checks;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Linq.Expressions;
        using System.Reflection;
        namespace DelegateMethodProbe;
        public static class Box<T>
        {
            public static T Get() => default!;
        }
        public static class EntryPoint
        {
            public static int Square(int x) => x * x;
            public static T Identity<T>(T value) => value;
            private static MethodInfo FromExpression(Expression<Func<int, int>> lambda) => ((MethodCallExpression)lambda.Body).Method;
            private static MethodInfo Generic<T>() => new Func<T, T>(Identity<T>).Method;
            private static int Opaque(Func<int, int> function)
            {
                try { return function.Method.Name == "Square" && function.Method == new Func<int, int>(Square).Method ? 1 : 0; }
                catch (PlatformNotSupportedException) { return -100; }
            }
            public static int Run(int input)
            {
                var square = new Func<int, int>(Square).Method;
                var checks = 0;
                if (square.Name == "Square") checks++;
                if (square.IsStatic) checks++;
                if (ReferenceEquals(square, FromExpression(x => Square(x)))) checks++;
                if (Generic<int>().Name == "Identity" && !ReferenceEquals(Generic<int>(), Generic<string>())) checks++;
                if (ReferenceEquals(Generic<int>(), Generic<int>())) checks++;
                if (new Func<int>(Box<int>.Get).Method.Name == "Get") checks++;
                checks += Opaque(Square);
                return checks == 7 ? input + 1 : -checks;
            }
        }
        """;
}
