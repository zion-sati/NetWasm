// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A call passing an object of a known class, or null, to a method that calls through it or tests it calls a copy of the
// method with the value fixed, at every optimizing level: each copy is its own function, its interface call on the
// object is direct, and the program computes what it did. A copy that lost its value would be the method itself, which
// computes the same, so these tests look at the copies, not only the result.
public sealed class KnownArgumentCopyCompilationTests
{
    internal const string Source = """
        public interface IShape { int Area(); }

        public sealed class Square(int side) : IShape
        {
            public int Area() => side * side;
        }

        public sealed class Circle(int radius) : IShape
        {
            public int Area() => 3 * radius * radius;
        }

        public static class EntryPoint
        {
            private static int Total(IShape shape, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++)
                {
                    total += shape.Area();
                }
                return total;
            }

            private static int Guarded(IShape shape) => shape == null ? -1 : shape.Area();

            private static int Repeat(System.Func<int, int> read, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++)
                {
                    total += read(index);
                }
                return total;
            }

            private static int Tripled(int value) => value * 3;

            private static int Doubled(int value) => value * 2;

            // A new delegate, a lambda over a local, and the two C# caches: a lambda that captures nothing and a method group.
            public static int Run(int input) =>
                Total(new Square(input), 3) + Total(new Circle(input), 2) + Guarded(null) + Guarded(new Square(2)) +
                Repeat(new System.Func<int, int>(Tripled), 4) + Repeat(value => value + input, 2) +
                Repeat(static value => value * 7, 3) + Repeat(Doubled, 2);
        }
        """;

    // Without inlining and constant arguments every copy stays. With them the whole-program reductions fold each Guarded
    // copy's call to its answer (-1, and 4 from the Square the call allocates), and Total comes into Run at every level, as
    // it takes a shape made for it, so the shape becomes locals.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Os, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void TheCopyingPresetsCallCopiesWithTheValuesFixed(FinalWasmOptimization optimization, bool copiesOnly)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization, overrides: copiesOnly
            ? KnownConstantCopyCompilationTests.CopiesOnly
            : null);
        var copies = Copies(result);

        Assert.Equal(
            copiesOnly
                ?
                [
                    "EntryPoint::Guarded[0=exact:Fixture::Square]", "EntryPoint::Guarded[0=null]",
                    "EntryPoint::Total[0=exact:Fixture::Circle]", "EntryPoint::Total[0=exact:Fixture::Square]",
                ]
                : Array.Empty<string>(),
            copies.Keys.Where(static name => !name.Contains("=delegate:", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        var run = Assert.Single(result.Program.Methods.Values, static body => body.Method.Definition.Name == "Run").Body;
        Assert.Equal(copiesOnly, run.Instructions.Any(static instruction =>
            instruction.Operation == CilOperation.NewObject &&
            instruction.Operand is CilOperand.MethodInstance { Value.DeclaringType.FullName: "Square" or "Circle" }));
        foreach (var (name, body) in copies)
        {
            Assert.DoesNotContain(body.Instructions, instruction =>
                instruction.Operation == CilOperation.CallVirtual &&
                instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Area" });
        }
        // 5 * 5 * 3 + 3 * 5 * 5 * 2 - 1 + 2 * 2 + 3 * (0 + 1 + 2 + 3) + (0 + 5) + (1 + 5) + 7 * (0 + 1 + 2) + 2 * (0 + 1)
        Assert.Equal(280, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // Each Repeat copy fixes its delegate, the two C# caches included: its Invoke calls Tripled or Doubled directly, and
    // each lambda directly. The closure's lambda takes the delegate's target, the closure, as its this. The cache's lambda
    // never reads its this, so the delegate's target is not read for it, at any setting. With inlining, the Repeat that is
    // given the closure's lambda comes into Run instead, and neither the closure nor its delegate is made. Tuned for speed,
    // every Repeat does.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Disabled, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O3, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.Oz, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O3, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Disabled)]
    public void TheCopyingPresetsCallADelegatesMethodDirectly(
        FinalWasmOptimization optimization, ManagedMethodInlining inlining, ManagedDeadValueElimination deadValues)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization,
            overrides: new(ManagedMethodInlining: inlining, DeadValueElimination: deadValues));

        var copies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.KnownArguments?.Arguments is [{ Index: 0, Value: KnownDelegateObject }])
            .ToDictionary(static body => (KnownDelegateObject)body.Method.KnownArguments!.Arguments[0].Value, static body => body.Body);

        var isCopied = inlining == ManagedMethodInlining.Disabled;
        string[] expected = isCopied ? ["DisplayClass", "Doubled", "Lambda", "Tripled"]
            : optimization == FinalWasmOptimization.Oz ? ["Doubled", "Lambda", "Tripled"]
            : [];
        Assert.Equal(expected, copies.Keys.Select(static bound => bound.Method switch
        {
            { DeclaringType.FullName: { } type } when type.EndsWith("<>c", StringComparison.Ordinal) => "Lambda",
            { DeclaringType.FullName: { } type } when type.Contains("DisplayClass", StringComparison.Ordinal) => "DisplayClass",
            var method => method.Definition.Name,
        }).Order(StringComparer.Ordinal));
        var run = Assert.Single(result.Program.Methods.Values, static body => body.Method.Definition.Name == "Run").Body;
        Assert.DoesNotContain(run.Instructions, static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Invoke" });
        Assert.Equal(isCopied, run.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject &&
            instruction.Operand is CilOperand.MethodInstance { Value.DeclaringType.FullName: { } made } && made.Contains("DisplayClass", StringComparison.Ordinal)));
        foreach (var (bound, body) in copies)
        {
            Assert.DoesNotContain(body.Instructions, static instruction =>
                instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Invoke" });
            Assert.Equal(isCopied, body.Instructions.Any(instruction =>
                instruction.Operation == CilOperation.Call &&
                instruction.Operand is CilOperand.MethodInstance { Value: var method } && method.CanonicalName == bound.Method.CanonicalName));
            var readsTarget = bound.Method.DeclaringType.FullName?.Contains("DisplayClass", StringComparison.Ordinal) == true;
            Assert.Equal(readsTarget, body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadField));
        }
        Assert.Equal(280, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // A delegate over a struct's instance method holds the struct boxed. Each Read copy calls the method directly with
    // the box unboxed as its this, so Next's writes stay in the box from one call to the next, as the delegate's calls keep
    // them, and the local the delegate was made from is not written. The speed levels go on to inline the copies into Run.
    private const string StructMethods = """
        public struct Counter(int start)
        {
            public int Next() => ++start;
        }

        public struct Holder<T>(T value)
        {
            public T Get() => value;
        }

        public static class EntryPoint
        {
            private static int Read(System.Func<int> read) => read() + read() * 10;

            public static int Run(int input)
            {
                var counter = new Counter(input);
                return Read(counter.Next) + Read(new Holder<int>(input).Get) * 100 + counter.Next() * 10000;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStructsMethodIsCalledWithItsBoxUnboxed(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization, StructMethods);

        var bodies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.DeclaringType.FullName == "EntryPoint")
            .ToArray();
        var copies = bodies.Where(static body => body.Method.KnownArguments?.Arguments is [{ Index: 0, Value: KnownDelegateObject }])
            .Select(static body => ((KnownDelegateObject)body.Method.KnownArguments!.Arguments[0].Value).Method.Definition.Name);

        Assert.Equal(optimization == FinalWasmOptimization.Oz ? ["Get", "Next"] : [], copies.Order(StringComparer.Ordinal));
        var instructions = bodies.SelectMany(static body => body.Body.Instructions).ToArray();
        Assert.DoesNotContain(instructions, static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Invoke" });
        Assert.Contains(instructions, static instruction =>
            instruction is { Operation: CilOperation.Unbox, Operand: CilOperand.TypeIdentity { Value.FullName: "Counter" } });
        // Read(Next) is 6 + 7 * 10, Read(Get) 5 + 5 * 10, and the local counter's own Next 6.
        Assert.Equal(76 + 55 * 100 + 6 * 10000, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0, ManagedKnownArgumentSpecialization.Auto)]
    [InlineData(FinalWasmOptimization.Os, ManagedKnownArgumentSpecialization.Disabled)]
    public void WithoutCopiesTheProgramCallsTheMethods(
        FinalWasmOptimization optimization, ManagedKnownArgumentSpecialization specialization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, optimization, overrides: new(KnownArgumentSpecialization: specialization));

        Assert.Empty(Copies(result));
        Assert.Equal(280, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // EqualityComparer<string>.Default passed to a helper that calls through the interface: the helper's copy knows the
    // comparer's class, so its Equals call goes straight to StringEqualityComparer's, which the inliner goes on to inline.
    // Tuned for speed, the copy comes into Run as well.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Auto)]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Disabled)]
    [InlineData(FinalWasmOptimization.O3, ManagedMethodInlining.Auto)]
    [InlineData(FinalWasmOptimization.Oz, ManagedMethodInlining.Auto)]
    public void ADefaultComparerPassedOnIsCalledDirectly(FinalWasmOptimization optimization, ManagedMethodInlining inlining)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System.Collections.Generic;

            public static class EntryPoint
            {
                private static int Count(IEqualityComparer<string> comparer, string[] values, string sought)
                {
                    var count = 0;
                    foreach (var value in values)
                    {
                        if (comparer.Equals(value, sought)) count++;
                    }
                    return count;
                }

                public static int Run(int input)
                {
                    string[] values = ["a", "b" + input, "a", "c"];
                    return Count(EqualityComparer<string>.Default, values, "a") * 10 +
                        Count(EqualityComparer<string>.Default, values, "b" + input);
                }
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization,
            OptimizationOverrides: new(ManagedMethodInlining: inlining)));

        // CoreLib's methods may get copies of their own.
        var copies = Copies(result).Where(static copy => copy.Key.StartsWith("EntryPoint::", StringComparison.Ordinal)).ToArray();
        var body = Assert.Single(result.Program.Methods.Values, static body => body.Method.Definition.Name == "Run").Body;
        if (inlining == ManagedMethodInlining.Auto && optimization != FinalWasmOptimization.Oz)
        {
            Assert.Empty(copies);
        }
        else
        {
            (var name, body) = Assert.Single(copies);
            Assert.StartsWith("EntryPoint::Count[0=exact:", name, StringComparison.Ordinal);
            Assert.EndsWith("System.Collections.Generic.StringEqualityComparer]", name, StringComparison.Ordinal);
        }
        Assert.DoesNotContain(body.Instructions, static instruction => instruction.Operation == CilOperation.CallVirtual);
        Assert.Equal(inlining == ManagedMethodInlining.Disabled, body.Instructions.Any(static instruction => instruction is
        {
            Operation: CilOperation.Call,
            Operand: CilOperand.MethodInstance { Value: { Definition.Name: "Equals", DeclaringType.FullName: "System.Collections.Generic.StringEqualityComparer" } },
        }));
        Assert.Equal(21, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // A callee that defaults its comparer (`comparer ??= EqualityComparer<T>.Default`) and calls through it: the copy for
    // null folds the test, so the store always runs and the loads after it read the getter's comparer; the copy for the
    // default folds the store away and reads the value it was passed. Either way the Equals call is no interface call,
    // in the helper, in MemoryExtensions.SequenceEqual over spans of strings, and in LINQ's SequenceEqual over a list
    // (its first `??=`) and over enumerators (its second, after two `using` declarations, so read inside try/finally).
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AComparerTheCalleeDefaultsIsNoInterfaceCall(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            public static class EntryPoint
            {
                private static int Count(string[] values, string sought, IEqualityComparer<string>? comparer = null)
                {
                    comparer ??= EqualityComparer<string>.Default;
                    var count = 0;
                    foreach (var value in values)
                    {
                        if (comparer.Equals(value, sought)) count++;
                    }
                    return count;
                }

                public static int Run(int input)
                {
                    string[] values = ["a", "b" + input, "a", "c"];
                    string[] same = ["a", "b" + input, "a", "c"];
                    return Count(values, "a") * 100 + Count(values, "b" + input, EqualityComparer<string>.Default) * 10 +
                        (MemoryExtensions.SequenceEqual(values, same, null) ? 1 : 0) +
                        (Array.AsReadOnly(values).SequenceEqual(Array.AsReadOnly(same)) ? 1000 : 0) +
                        (values.Select(static value => value).SequenceEqual(same) ? 10000 : 0);
                }
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));
        var copies = Copies(result);

        var counts = copies.Where(static copy => copy.Key.StartsWith("EntryPoint::Count[", StringComparison.Ordinal)).ToArray();
        // Tuned for speed, the copy for the default comes into Run.
        Assert.Equal(optimization == FinalWasmOptimization.Oz ? 2 : 1, counts.Length);
        Assert.Contains(counts, static copy => copy.Key == "EntryPoint::Count[2=null]");
        Assert.Equal(optimization == FinalWasmOptimization.Oz, counts.Any(static copy => copy.Key.EndsWith("StringEqualityComparer]", StringComparison.Ordinal)));
        // LINQ's also tests its sources for ICollection, which their declared types answer, so its copies fix that too.
        var sequences = copies.Where(static copy => copy.Key.Contains("::SequenceEqual[", StringComparison.Ordinal) &&
            copy.Key.EndsWith("2=null]", StringComparison.Ordinal)).ToArray();
        Assert.Contains(sequences, static copy => copy.Key.StartsWith("System.MemoryExtensions::", StringComparison.Ordinal));
        Assert.Contains(sequences, static copy => copy.Key.StartsWith("System.Linq.Enumerable::", StringComparison.Ordinal));
        var run = Assert.Single(result.Program.Methods.Values, static body => body.Method.Definition.Name == "Run").Body;
        Assert.All([run, .. counts.Concat(sequences).Select(static copy => copy.Value)], static body => Assert.DoesNotContain(body.Instructions, static instruction =>
            instruction.Operation == CilOperation.CallVirtual &&
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Equals" }));
        Assert.Equal(11211, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // A copy's frames are its method's: the stack traces a copy and a copy of a generic method's instance throw, and those
    // of a lambda that throws inside Array.Sort's copies over it (the comparer's exception and the one Sort wraps it in),
    // read the same at O1 as at O0, where there are no copies, even though no call reaches the methods themselves. Inlining
    // is off: an inlined method has no frame of its own.
    [Fact]
    public void ACopysFramesReadAsItsMethods()
    {
        const string source = """
            using System;

            public interface IShape { int Area(); }

            public static class EntryPoint
            {
                private static int Fail(IShape shape)
                {
                    if (shape == null) throw new InvalidOperationException("plain");
                    return shape.Area();
                }

                private static class Generic<T>
                {
                    public static int Fail(IShape shape)
                    {
                        if (shape == null) throw new InvalidOperationException("generic");
                        return shape.Area();
                    }
                }

                public static int Run(int input)
                {
                    string plain, generic;
                    try { Fail(null); plain = ""; } catch (Exception error) { plain = error.StackTrace ?? ""; }
                    try { Generic<int>.Fail(null); generic = ""; } catch (Exception error) { generic = error.StackTrace ?? ""; }
                    string sorted;
                    try
                    {
                        Array.Sort(new[] { 3, 1, input, 2 }, static (left, right) => left == 2 ? throw new ArgumentException("compare") : left - right);
                        sorted = "";
                    }
                    catch (InvalidOperationException error)
                    {
                        sorted = (error.InnerException?.StackTrace ?? "") + "|" + (error.StackTrace ?? "");
                    }
                    if (!plain.Contains("Fail") || !generic.Contains("Generic") || !sorted.Contains("Sort") ||
                        (plain + generic + sorted).Contains("=delegate:") || (plain + generic).Contains("[0="))
                    {
                        return -1;
                    }
                    var hash = 17;
                    foreach (var c in plain + "|" + generic + "|" + sorted) hash = unchecked(hash * 31 + c);
                    return hash;
                }
            }
            """;
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        int Trace(FinalWasmOptimization optimization, ManagedMethodInlining inlining) => executor.Execute(
            new CompilationScenario("CopyFrames", source, "EntryPoint", true, WasmTarget.Wasm32, 1, [])
            {
                EmitStackTrace = true,
                Optimization = optimization,
                OptimizationOverrides = new(ManagedMethodInlining: inlining),
            });

        var method = Trace(FinalWasmOptimization.O0, ManagedMethodInlining.Auto);

        Assert.NotEqual(-1, method);
        Assert.Equal(method, Trace(FinalWasmOptimization.O1, ManagedMethodInlining.Disabled));
    }

    private static CompilationResult Compile(
        TestAssets assets,
        FinalWasmOptimization optimization,
        string source = Source,
        WasmOptimizationOverrides? overrides = null)
    {
        var assembly = assets.CompileOptimizedSource("Fixture", source);
        return NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization,
            OptimizationOverrides: overrides));
    }

    // Each copy the program reached, by its method's name and its fixed values (each value's types by assembly-free
    // name), with its body. A copy's loop twin shares its name and fixed values, so it is left out.
    private static Dictionary<string, CilMethodBody> Copies(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.KnownArguments is not null && body.Method.Definition.LoopTwinOf is null)
            .ToDictionary(
                static body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}" +
                    body.Method.KnownArguments!.CanonicalText.Replace("[Fixture]", "Fixture::", StringComparison.Ordinal),
                static body => body.Body,
                StringComparer.Ordinal);
}
