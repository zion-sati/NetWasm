// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class InitialValueObstacleFinderTests
{
    [Theory]
    [InlineData("static int Value = 5;", null)]
    [InlineData("static string Value = string.Concat(\"a\", 5.ToString());", null)]
    [InlineData("static object Value = new System.Text.StringBuilder();", null)]
    [InlineData("static int Value = Plain.Old;", null)]
    [InlineData("static int Value = 5; static int Twice = Value * 2;", null)]
    [InlineData("static System.Func<int> Value = () => 5;", null)]
    [InlineData("static int Value = Plain.Make();", "the initial value of C.Value runs Plain::Make, which is code of the app")]
    [InlineData("static object Value = new Plain();", "the initial value of C.Value runs Plain::.ctor, which is code of the app")]
    [InlineData("static string Value = new Plain().ToString() + Plain.Make();", "the initial value of C.Value runs Plain::.ctor, which is code of the app")]
    [InlineData("static string Value = Plain.Kept.Name();", "the initial value of C.Value runs Plain::Name, which is code of the app")]
    [InlineData("static int Had; static int Value = Had * 2;", null)]
    [InlineData("static int First = 5; static int Value = Started.Value;", "the initial value of C.Value reads Started.Value, whose class has a static constructor")]
    [InlineData("static int Value = System.Threading.Interlocked.Increment(ref Plain.Old);", "the initial value of C.Value may change Plain.Old")]
    [InlineData("static int Value = Plain.Library();", "the initial value of C.Value calls a delegate, which may run code of the app")]
    [InlineData("static int Value = Plain.Handler();", "the initial value of C.Value calls a delegate, which may run code of the app")]
    [InlineData("static int? Value = Plain.Library?.Invoke();", "the initial value of C.Value calls a delegate, which may run code of the app")]
    [InlineData("static int Value = ((System.Func<int>)(() => 5))();", "the initial value of C.Value calls a delegate, which may run code of the app")]
    [InlineData("static unsafe int Value = Plain.Pointer();", "the initial value of C.Value calls a function pointer, which may run code of the app")]
    [InlineData("static int Value = Invoker.Invoke();", "the initial value of C.Value runs Invoker::Invoke, which is code of the app")]
    [InlineData("static System.Func<int> Value = Plain.Library;", null)]
    [InlineData("static System.Delegate Value = System.Delegate.Combine(Plain.Library, Plain.Handler);", null)]
    [InlineData("static int Had = 5;", "C.Had has an initial value now, and the app has the field already")]
    public void OnlyWhatOutlivesOrTouchesTheFieldIsInTheWay(string fields, string? obstacle)
    {
        using var program = new LoadedFields($$"""
            public class C { {{fields}} }
            public delegate int Handler();
            public class Invoker { public static int Invoke() => 5; }
            public unsafe class Plain
            {
                public static int Old; public static Plain Kept; public static int Make() => 5; public virtual string Name() => "";
                public static System.Func<int> Library; public static Handler Handler; public static delegate*<int> Pointer;
            }
            public class Started { public static int Value = 6; }
            """);
        var added = program.Fields.Where(static field => field.Name is not ("Had" or "Old" or "Kept" or "Library" or "Handler" or "Pointer"))
            .Where(field => program.Services.Types.GetTypeDefinition(field.DeclaringType).Name == "C").Select(static field => field.Key).ToHashSet();

        Assert.Equal(obstacle, Finder.Find(Code(program), new(Class(program), added, App, program.Services)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields("public class C { static int Value = 5; }");

        Assert.Throws<ArgumentNullException>("effects", () => new InitialValueObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("constructor", () => Finder.Find(null!, new(Class(program), new HashSet<EntityKey>(), App, program.Services)));
        Assert.Throws<ArgumentNullException>("scope", () => Finder.Find(Code(program), null!));
        Assert.All<IInitialValueEffectFinder>([new IndirectCallEffectFinder(), new AppCallEffectFinder(), new AppFieldEffectFinder(), new LiveObjectEffectFinder()], finder =>
        {
            Assert.Throws<ArgumentNullException>("code", () => finder.Find(null!, 0, new(Class(program), new HashSet<EntityKey>(), App, program.Services)));
            Assert.Throws<ArgumentNullException>("scope", () => finder.Find(Code(program), 0, null!));
        });
    }

    // Old, Many and Shared are the app's; what the value makes itself is its own, and reading the app's is harmless.
    [Theory]
    [InlineData("static int[] Value = [Plain.Many[0], 2];", false)]
    [InlineData("static string[] Value = [Plain.Kept, string.Concat(\"a\", Plain.Kept), Plain.Kept ?? \"b\"];", false)]
    [InlineData("static System.Collections.Generic.List<string> Value = [\"a\", Plain.Kept];", false)]
    [InlineData("static int[] Value = [.. Plain.Many, 2];", false)]
    [InlineData("static int[][] Value = [Plain.Many, [2]];", false)]
    [InlineData("static int[,] Value = { { 1, 2 }, { Plain.Many[0], 4 } };", false)]
    [InlineData("static Point Value = new() { X = 5 };", false)]
    [InlineData("static Point Value = Plain.Shared with { X = 5 };", false)]
    [InlineData("static int Value = Plain.Points[0].X;", false)]
    [InlineData("static System.Text.StringBuilder Value = new System.Text.StringBuilder(Plain.Kept) { Capacity = 9 };", false)]
    [InlineData("static int Value = Plain.Many[0]++;", true)]
    [InlineData("static int Value = Plain.Grid[0, 0] = 5;", true)]
    [InlineData("static int Value = Plain.Grid[0, 0] + (new int[2, 2])[1, 1];", false)]
    [InlineData("static int Value = System.Threading.Interlocked.Increment(ref Plain.Grid[0, 0]);", true)]
    [InlineData("static object Value = Plain.Objects[0] = \"a\";", true)]
    [InlineData("static int Value = Plain.Points[0].X = 5;", true)]
    [InlineData("static Point Value = Plain.Points[0] = new() { X = 5 };", true)]
    [InlineData("static int Value = Plain.Box.X = 5;", true)]
    [InlineData("static int Value = (Plain.Kept == null ? Plain.Many : Plain.More)[0]++;", true)]
    [InlineData("static int Value = Plain.Any is int[] many ? many[0]++ : 1;", true)]
    [InlineData("static int Value = new System.Span<int>(Plain.Many)[0]++;", true)]
    [InlineData("static int Value = System.MemoryExtensions.AsSpan(Plain.Many)[1..][0]++;", true)]
    [InlineData("static int Value = System.Threading.Interlocked.Increment(ref Plain.Many[0]);", true)]
    [InlineData("static int Value = System.Threading.Interlocked.Increment(ref Plain.Box.X);", true)]
    [InlineData("static int Value = System.Threading.Interlocked.Increment(ref (new int[1])[0]);", false)]
    public void AStoreIntoWhatTheAppHasIsInTheWay(string field, bool live)
    {
        using var program = new LoadedFields($$"""
            public class C { {{field}} }
            public struct Point { public int X; }
            public class Holder { public int X; }
            public class Plain
            {
                public static int[] Many, More; public static int[,] Grid; public static object[] Objects; public static Point[] Points; public static Point Shared;
                public static Holder Box; public static string Kept; public static object Any;
            }
            """);

        Assert.Equal(live ? "the initial value of C.Value may change an object or array that the app has already" : null,
            Finder.Find(Code(program), new(Class(program), new HashSet<EntityKey> { program.Fields.Single(static found => found.Name == "Value").Key }, App, program.Services)));
    }

    [Fact]
    public void ReadingTheCodeNeedsItsInputs()
    {
        using var program = new LoadedFields("public class C { static int Value = 5; }");
        Assert.Throws<ArgumentNullException>("constructor", () => program.CodeReaders.Create(program.Metadata, program.Services).Read(null!));
        Assert.Throws<ArgumentNullException>("program", () => program.CodeReaders.Create(null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => program.CodeReaders.Create(program.Metadata, null!));
        Assert.Throws<ArgumentNullException>("bodies", static () => new InitialValueCodeReaderFactory(null!, Fake<IControlFlowGraphBuilderFactory>(), Fake<ITypedStackValidatorFactory>(), Fake<IMethodInstanceResolverFactory>(), Fake<ICalledMethodResolverFactory>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("graphs", static () => new InitialValueCodeReaderFactory(Fake<IMethodBodyReaderFactory>(), null!, Fake<ITypedStackValidatorFactory>(), Fake<IMethodInstanceResolverFactory>(), Fake<ICalledMethodResolverFactory>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("stacks", static () => new InitialValueCodeReaderFactory(Fake<IMethodBodyReaderFactory>(), Fake<IControlFlowGraphBuilderFactory>(), null!, Fake<IMethodInstanceResolverFactory>(), Fake<ICalledMethodResolverFactory>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("methodInstances", static () => new InitialValueCodeReaderFactory(Fake<IMethodBodyReaderFactory>(), Fake<IControlFlowGraphBuilderFactory>(), Fake<ITypedStackValidatorFactory>(), null!, Fake<ICalledMethodResolverFactory>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("calledMethods", static () => new InitialValueCodeReaderFactory(Fake<IMethodBodyReaderFactory>(), Fake<IControlFlowGraphBuilderFactory>(), Fake<ITypedStackValidatorFactory>(), Fake<IMethodInstanceResolverFactory>(), null!, Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("liveObjects", static () => new InitialValueCodeReaderFactory(Fake<IMethodBodyReaderFactory>(), Fake<IControlFlowGraphBuilderFactory>(), Fake<ITypedStackValidatorFactory>(), Fake<IMethodInstanceResolverFactory>(), Fake<ICalledMethodResolverFactory>(), null!));
        Assert.Throws<ArgumentNullException>("bodies", static () => new InitialValueCodeReader(null!, Fake<IMethodRewriteRule>(), Fake<IControlFlowGraphBuilder>(), Fake<ITypedStackValidator>(), Fake<IPushedValueCounter>(), Fake<IStackSlotOriginAnalyzer>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("arrayMethods", static () => new InitialValueCodeReader(Fake<IMethodBodyReader>(), null!, Fake<IControlFlowGraphBuilder>(), Fake<ITypedStackValidator>(), Fake<IPushedValueCounter>(), Fake<IStackSlotOriginAnalyzer>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("graphs", static () => new InitialValueCodeReader(Fake<IMethodBodyReader>(), Fake<IMethodRewriteRule>(), null!, Fake<ITypedStackValidator>(), Fake<IPushedValueCounter>(), Fake<IStackSlotOriginAnalyzer>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("stacks", static () => new InitialValueCodeReader(Fake<IMethodBodyReader>(), Fake<IMethodRewriteRule>(), Fake<IControlFlowGraphBuilder>(), null!, Fake<IPushedValueCounter>(), Fake<IStackSlotOriginAnalyzer>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("pushes", static () => new InitialValueCodeReader(Fake<IMethodBodyReader>(), Fake<IMethodRewriteRule>(), Fake<IControlFlowGraphBuilder>(), Fake<ITypedStackValidator>(), null!, Fake<IStackSlotOriginAnalyzer>(), Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("origins", static () => new InitialValueCodeReader(Fake<IMethodBodyReader>(), Fake<IMethodRewriteRule>(), Fake<IControlFlowGraphBuilder>(), Fake<ITypedStackValidator>(), Fake<IPushedValueCounter>(), null!, Fake<ILiveObjectFinder>()));
        Assert.Throws<ArgumentNullException>("liveObjects", static () => new InitialValueCodeReader(Fake<IMethodBodyReader>(), Fake<IMethodRewriteRule>(), Fake<IControlFlowGraphBuilder>(), Fake<ITypedStackValidator>(), Fake<IPushedValueCounter>(), Fake<IStackSlotOriginAnalyzer>(), null!));
        Assert.Throws<ArgumentNullException>("code", static () => new LiveObjectFinder().Find(null!));
    }

    // Where the code does not tell what it changes, it may be the app's: a value of two branches, and a store that nothing reaches.
    [Fact]
    public void AStoreIntoWhatTheCodeDoesNotTellIsInTheWay()
    {
        using var program = new LoadedFields("public class C { static int Value = 5; }");
        InitialValueScope scope = new(Class(program), new HashSet<EntityKey>(), App, program.Services);
        CilInstruction store = new(1, 2, CilOperation.StoreObject, new CilOperand.None()), call = new(1, 2, CilOperation.Call, new CilOperand.None());

        Assert.Equal([true, true, true, false], new[]
        {
            Find(store), Find(store, new InitialValueInput(null, CliValueKind.ManagedReference)), Find(call, new InitialValueInput(null, CliValueKind.ManagedAddress)),
            Find(store, new InitialValueInput(0, CliValueKind.ManagedReference)),
        });

        bool Find(CilInstruction instruction, params InitialValueInput[] inputs) =>
            new LiveObjectEffectFinder().Find(new([new(0, 1, CilOperation.LoadNull, new CilOperand.None()), instruction], [[], [.. inputs]]), 1, scope) is not null;
    }

    [Fact]
    public void AnInstructionThatNothingReachesHasNoInputs()
    {
        using var program = new LoadedFields("public class C { static int Value = 5; }");
        var constructor = program.StaticConstructor("C");
        var body = program.Body(constructor);
        var end = body.Instructions[^1].NextOffset;
        body = body with { Instructions = [.. body.Instructions, new(end, end + 1, CilOperation.Pop, new CilOperand.None()), new(end + 1, end + 2, CilOperation.Return, new CilOperand.None())] };
        var bodies = EmissionFixtures.Fake<IMethodBodyReader>((_, _) => body);
        var readers = new InitialValueCodeReaderFactory(EmissionFixtures.Fake<IMethodBodyReaderFactory>((_, _) => bodies), program.Service<IControlFlowGraphBuilderFactory>(),
            program.Service<ITypedStackValidatorFactory>(), program.Service<IMethodInstanceResolverFactory>(), program.Service<ICalledMethodResolverFactory>(), new LiveObjectFinder());

        var code = readers.Create(program.Metadata, program.Services).Read(constructor);

        Assert.Single(code.Inputs[^4]);
        Assert.Empty(code.Inputs[^2]);
    }

    private static T Fake<T>() where T : class => EmissionFixtures.Fake<T>(static (_, _) => null);

    private static EntityKey Class(LoadedFields program) => program.StaticConstructor("C").DeclaringType;

    private static InitialValueCode Code(LoadedFields program) => program.CodeReaders.Create(program.Metadata, program.Services).Read(program.StaticConstructor("C"));

    private static InitialValueObstacleFinder Finder => new([new IndirectCallEffectFinder(), new AppCallEffectFinder(), new AppFieldEffectFinder(), new LiveObjectEffectFinder()]);

    private static HashSet<string> App => ["App"];
}
