// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Exceptions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StackTraceMethodPlanBuilderTests
{
    [Fact]
    public void DisabledBuildDoesNotResolveMetadata()
    {
        var plan = Create(null!, null!, null!, null!).Build(
            false,
            default,
            default,
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty,
            running: null);

        Assert.Same(StackTraceMethodPlan.Disabled, plan);
    }

    [Fact]
    public void AssignsDeterministicIdsAndSidecarNames()
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();
        var fields = new FixedExceptionFieldLayoutResolver(29);
        var directMethod = EmitterTestSupport.EntryKey;

        var plan = Create(program, program, fields, layouts).Build(
            true,
            [directMethod],
            [new("Example.Generic<System.Int32>.Run()", directMethod)],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty,
            running: null);

        Assert.Equal(1, plan.DirectMethodIds[directMethod]);
        Assert.Equal(2, plan.ConstructedMethodIds[
            "Example.Generic<System.Int32>.Run()"]);
        Assert.Collection(plan.Symbols,
            symbol =>
            {
                Assert.Equal(1, symbol.Id);
                Assert.Equal(
                    program.Format(program.GetMethod(directMethod)),
                    symbol.Name);
            },
            symbol =>
            {
                Assert.Equal(2, symbol.Id);
                Assert.Equal(program.Format(program.GetMethod(directMethod)), symbol.Name);
            });
        Assert.Equal(29, plan.ExceptionTraceOffset);
        Assert.Equal(layouts.StringTypeId.Value, plan.StringTypeId);
        Assert.Equal("_stackTrace", fields.RequestedField);
    }

    // Two instances of a method have an ID each, by their own names, and one name: their definition's, on their lines too.
    [Fact]
    public void InstancesOfAMethodShareItsName()
    {
        var program = new FakeProgram();
        var run = new EntityKey(EmitterTestSupport.EntryKey.Assembly, 0x06000401);
        var methods = new MethodTable(new() { [run] = program.GetMethod(EmitterTestSupport.EntryKey) with { Key = run, Name = "Run" } });

        var plan = Create(methods, program, new FixedExceptionFieldLayoutResolver(29), new RecordingLayoutProvider()).Build(
            true,
            [],
            [new("G<int>", run), new("G<long>", run)],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty.Add(run, [new(0, "a.cs", 3)]),
            running: null);

        var name = program.Format(methods.GetMethod(run));
        Assert.Equal((1, 2), (plan.ConstructedMethodIds["G<int>"], plan.ConstructedMethodIds["G<long>"]));
        Assert.Equal([run, run], [plan.ConstructedDefinitions["G<int>"], plan.ConstructedDefinitions["G<long>"]]);
        Assert.Equal([new(1, name), new(2, name), new(3, name + " in a.cs:line 3"), new(4, name + " in a.cs:line 3")], plan.Symbols);
        Assert.Equal([new(0, 3)], plan.LocationSymbols[1]);
        Assert.Equal([new(0, 4)], plan.LocationSymbols[2]);
    }

    // .NET's StackTrace.ShowInStackTrace leaves out a method marked
    // StackTraceHidden, or whose type is, and an AggressiveInlining method.
    [Fact]
    public void HiddenMethodsRecordNoFrames()
    {
        var program = new FakeProgram();
        var shown = EmitterTestSupport.EntryKey;
        var entry = program.GetMethod(shown);
        var hidden = new EntityKey(shown.Assembly, 0x06000101);
        var inlined = new EntityKey(shown.Assembly, 0x06000102);
        var genericHidden = new EntityKey(shown.Assembly, 0x06000103);
        var methods = new MethodTable(new()
        {
            [shown] = entry,
            [hidden] = entry with { Key = hidden, Name = "Throw", IsStackTraceHidden = true },
            [inlined] = entry with { Key = inlined, Name = "Inlined", IsAggressiveInlining = true },
            [genericHidden] = entry with { Key = genericHidden, Name = "ThrowFor", IsStackTraceHidden = true },
        });

        var plan = Create(methods, program, new FixedExceptionFieldLayoutResolver(29), new RecordingLayoutProvider()).Build(
            true,
            [hidden, shown, inlined],
            [new("Example.Helpers.ThrowFor<System.Int32>()", genericHidden), new("Example.Generic<System.Int32>.Run()", shown)],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty,
            running: null);

        Assert.Equal([shown], plan.DirectMethodIds.Keys);
        Assert.Equal(1, plan.DirectMethodIds[shown]);
        Assert.Equal(["Example.Generic<System.Int32>.Run()"], plan.ConstructedMethodIds.Keys);
        Assert.Equal([1, 2], plan.Symbols.Select(static symbol => symbol.Id));
    }

    // A loop twin records its locations in its method's frame, under the method's id: it is no frame of its own.
    [Fact]
    public void ALoopTwinRecordsNoFrameOfItsOwn()
    {
        var program = new FakeProgram();
        var template = program.GetMethod(EmitterTestSupport.EntryKey);
        var method = template with { Key = new EntityKey(template.Key.Assembly, 0x06000301), Name = "Scan" };
        var twin = LoopTwins.Definition(method);
        var methods = new MethodTable(new() { [method.Key] = method, [twin.Key] = twin });

        var plan = Create(methods, program, new FixedExceptionFieldLayoutResolver(29), new RecordingLayoutProvider()).Build(
            true,
            [method.Key, twin.Key],
            [new("Example.Generic<System.Int32>.Scan()", twin.Key)],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty,
            running: null);

        Assert.Equal([method.Key], plan.DirectMethodIds.Keys);
        Assert.Empty(plan.ConstructedMethodIds);
    }

    // A runtime-async method whose separate body the program compiles is its entry: the body's frame stands for the
    // method, so the entry records none. A program that compiles no body (no separation at its level) shows the method.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARuntimeAsyncEntryRecordsNoFrameWhereItsBodyIsCompiled(bool bodyCompiled)
    {
        var program = new FakeProgram();
        var template = program.GetMethod(EmitterTestSupport.EntryKey);
        var method = new EntityKey(template.Key.Assembly, 0x06000201);
        var body = new EntityKey(template.Key.Assembly, unchecked((int)0xC6000201));
        var generic = new EntityKey(template.Key.Assembly, 0x06000202);
        var genericBody = new EntityKey(template.Key.Assembly, unchecked((int)0xC6000202));
        var methods = new MethodTable(new()
        {
            [method] = template with { Key = method, Name = "Run", IsRuntimeAsync = true, RuntimeAsyncBody = body },
            [body] = template with { Key = body, Name = "Run", RuntimeAsyncBodyOf = method },
            [generic] = template with { Key = generic, Name = "Map", IsRuntimeAsync = true, RuntimeAsyncBody = genericBody },
            [genericBody] = template with { Key = genericBody, Name = "Map", RuntimeAsyncBodyOf = generic },
        });

        var plan = Create(methods, program, new FixedExceptionFieldLayoutResolver(29), new RecordingLayoutProvider()).Build(
            true,
            bodyCompiled ? [method, body] : [method],
            bodyCompiled
                ? [new("Example.Map<System.Int32>()", generic), new("Example.Map<System.Int32>()#body", genericBody)]
                : [new("Example.Map<System.Int32>()", generic)],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty,
            running: null);

        Assert.Equal(bodyCompiled ? [body] : [method], plan.DirectMethodIds.Keys);
        Assert.Equal(bodyCompiled ? ["Example.Map<System.Int32>()#body"] : ["Example.Map<System.Int32>()"],
            plan.ConstructedMethodIds.Keys);
    }

    [Fact]
    public void RejectsEnabledPlanWithoutReachableExceptionField()
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();

        var error = Assert.Throws<InvalidOperationException>(() =>
            Create(program, program,
                new FixedExceptionFieldLayoutResolver(null), layouts).Build(
                    true,
                    [EmitterTestSupport.EntryKey],
                    [],
                    ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty,
            running: null));

        Assert.Contains("System.Exception._stackTrace", error.Message,
            StringComparison.Ordinal);
    }

    private static readonly Func<
        IMethodRepository,
        ISymbolFormatter,
        IExceptionFieldLayoutResolver,
        ITypeLayoutProvider,
        IStackTraceMethodPlanBuilder> Create =
        static (methods, symbols, fields, layouts) =>
            new StackTraceMethodPlanBuilder(methods, symbols, fields, layouts, new StackTraceMethodClassifier(),
                new StackTraceTableBuilderFactory(new EditedSymbolPlanner(), new MovedLineNamer(), new SymbolNamesFactory()));

    private sealed class MethodTable(Dictionary<EntityKey, MethodDefinitionModel> methods) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => methods[key];
    }

    private sealed class FixedExceptionFieldLayoutResolver(int? offset) :
        IExceptionFieldLayoutResolver
    {
        public string? RequestedField { get; private set; }

        public int? Resolve(string fieldName)
        {
            RequestedField = fieldName;
            return offset;
        }
    }
}
