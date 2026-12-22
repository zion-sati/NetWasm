// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The analyzer's entry stacks: each slot's declared type from the instruction that produced it,
// closed over the body's generic context, and unknown where paths disagree or nothing declares one.
public sealed class StaticReferenceTypeAnalyzerTests
{
    private static readonly AssemblyIdentity Assembly = new("StaticTypes");
    private static readonly CliTypeIdentity A = CliTypeIdentity.Named(Assembly, "Fixtures", "A", false);
    private static readonly CliTypeIdentity B = CliTypeIdentity.Named(Assembly, "Fixtures", "B", false);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Fixtures", "Box`1", false);
    private static readonly CliTypeIdentity TypeParameter = CliTypeIdentity.GenericParameter(method: false, 0);
    private static readonly CliTypeIdentity MethodParameter = CliTypeIdentity.GenericParameter(method: true, 0);
    private static readonly EntityKey FieldKey = new(Assembly, 0x04000001);

    [Fact]
    public void RejectsAMissingGraphOrCounter()
    {
        Assert.Throws<ArgumentNullException>(() => Analyzer(new()).Analyze(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new StaticReferenceTypeAnalyzer(new Calls([]), new Fields(), new SlotDeclaredTypeReader(new ArgumentTypeReader()), null!));
    }

    // Three paths meet: two load A and one B, so the slot is unknown after the join; where every
    // path loads A it stays A. An argument the method does not declare has no type.
    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void PathsThatDisagreeLeaveTheSlotUnknown(int middleLocal, bool agree)
    {
        var body = Body(
            null,
            (CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(0), 0),
            (CilOperation.Branch, new CilOperand.BranchTarget(9), 1),
            (CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(middleLocal), 0),
            (CilOperation.Branch, new CilOperand.BranchTarget(9), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(0), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(new()).Analyze(body.Graph);

        Assert.Equal([null], types[1]);
        Assert.Equal([agree ? A : null], types[9]);
    }

    [Fact]
    public void EachProducerDeclaresItsType()
    {
        var calls = new Dictionary<int, MethodInstanceModel>
        {
            [19] = Method(B, "Act", isStatic: true, CliTypeIdentity.FromStackKind(CliValueKind.Void)),
            [20] = Method(B, "Read", isStatic: true, B),
            [27] = Method(B, ".ctor", isStatic: false, CliTypeIdentity.FromStackKind(CliValueKind.Void)),
        };
        var owner = CliTypeIdentity.GenericInstantiation(Box, [A]);
        var body = Body(
            Method(owner, "Run", isStatic: false, CliTypeIdentity.FromStackKind(CliValueKind.Void), TypeParameter),
            (CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadArgument, new CilOperand.Index(1), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadArgument, new CilOperand.Index(5), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(0), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(1), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(9), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.LoadField, new CilOperand.Entity(FieldKey), 1),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(Field(), owner, TypeParameter)), 0),
            (CilOperation.Duplicate, new CilOperand.None(), 1),
            (CilOperation.Pop, new CilOperand.None(), 2),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Call, new CilOperand.None(), 0),
            (CilOperation.Call, new CilOperand.None(), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.Void)), 1),
            (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.I4)), 1),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.NewObject, new CilOperand.None(), 0),
            (CilOperation.CastClass, new CilOperand.TypeIdentity(A), 1),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Call, new CilOperand.None(), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.NewObject, new CilOperand.None(), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(calls).Analyze(body.Graph);

        Assert.Equal([owner], types[1]);
        Assert.Equal([A], types[3]);
        Assert.Equal([null], types[5]);
        Assert.Equal([null], types[7]);
        Assert.Equal([A], types[9]);
        Assert.Equal([null], types[11]);
        Assert.Equal([null], types[13]);
        Assert.Equal([B], types[14]);
        Assert.Equal([A], types[16]);
        Assert.Equal([A, A], types[17]);
        Assert.Empty(types[20]);
        Assert.Equal([B], types[21]);
        Assert.Empty(types[24]);
        Assert.Equal([null], types[26]);
        Assert.Equal([B], types[28]);
        Assert.Equal([A], types[29]);
        Assert.Equal([null], types[31]);
        Assert.Equal([null], types[33]);
    }

    // A path whose value declares nothing (here a local past the local signature) leaves the joined slot unknown,
    // whichever side it comes from; an array newarr creates has its element's array type.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnUnknownPathLeavesTheJoinUnknown(bool unknownFallsThrough)
    {
        var body = Body(
            null,
            (CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(unknownFallsThrough ? 9 : 0), 0),
            (CilOperation.Branch, new CilOperand.BranchTarget(5), 1),
            (CilOperation.LoadLocal, new CilOperand.Index(unknownFallsThrough ? 0 : 9), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1), 0),
            (CilOperation.NewArray, new CilOperand.TypeIdentity(A), 1),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(new()).Analyze(body.Graph);

        Assert.Equal([null], types[5]);
        Assert.Equal([CliTypeIdentity.SzArray(A)], types[8]);
    }

    // A string literal is a string, and a null literal takes the type of the values it meets, as an argument written
    // with ?: or ?. does, on whichever path it comes; met with nothing typed it stays unknown.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LiteralsDeclareAStringAndNullTakesTheTypeItMeets(bool nullFallsThrough)
    {
        var body = Body(
            null,
            (CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4), 1),
            nullFallsThrough
                ? (CilOperation.LoadNull, new CilOperand.None(), 0)
                : (CilOperation.LoadLocal, new CilOperand.Index(0), 0),
            (CilOperation.Branch, new CilOperand.BranchTarget(5), 1),
            nullFallsThrough
                ? (CilOperation.LoadLocal, new CilOperand.Index(0), 0)
                : (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadString, new CilOperand.UserString("text"), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(new()).Analyze(body.Graph);

        Assert.Equal([A], types[5]);
        Assert.Equal([CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)], types[7]);
        Assert.Equal([null], types[9]);
    }

    // An element read from an array has the array's element type, by ldelem.ref from the array's static type and by
    // ldelem from its operand.
    [Fact]
    public void AnArraysElementHasItsElementType()
    {
        var calls = new Dictionary<int, MethodInstanceModel>
        {
            [0] = Method(B, "Items", isStatic: true, CliTypeIdentity.SzArray(A)),
        };
        var body = Body(
            null,
            (CilOperation.Call, new CilOperand.None(), 0),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(0), 1),
            (CilOperation.LoadArrayElementReference, new CilOperand.None(), 2),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(0), 1),
            (CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(B), 2),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(calls).Analyze(body.Graph);

        Assert.Equal([CliTypeIdentity.SzArray(A), null], types[2]);
        Assert.Equal([A], types[3]);
        Assert.Equal([B], types[7]);
    }

    // A filter's handler is not an exceptional successor of anything: the filter decides. When the protected code
    // always throws, the code after the handler follows only the handler, and is analyzed all the same.
    [Fact]
    public void AFiltersHandlerAndWhatFollowsOnlyItAreAnalyzed()
    {
        var body = Body(
            null,
            [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2)],
            (CilOperation.LoadNull, new CilOperand.None(), 0),
            (CilOperation.Throw, new CilOperand.None(), 1),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            (CilOperation.EndFilter, new CilOperand.None(), 1),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Leave, new CilOperand.BranchTarget(7), 0),
            (CilOperation.LoadLocal, new CilOperand.Index(0), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(new()).Analyze(body.Graph);

        Assert.Equal([null], types[2]);
        Assert.Equal([null], types[5]);
        Assert.Equal([A], types[8]);
    }

    // A finally runs on leave even when nothing in its protected code can throw.
    [Fact]
    public void AFinallyWhoseProtectedCodeCannotThrowIsAnalyzed()
    {
        var body = Body(
            null,
            [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 3, null, null)],
            (CilOperation.Leave, new CilOperand.BranchTarget(4), 0),
            (CilOperation.LoadLocal, new CilOperand.Index(0), 0),
            (CilOperation.Pop, new CilOperand.None(), 1),
            (CilOperation.EndFinally, new CilOperand.None(), 0),
            (CilOperation.Return, new CilOperand.None(), 0));

        var types = Analyzer(new()).Analyze(body.Graph);

        Assert.Equal([A], types[2]);
        Assert.Empty(types[4]);
    }

    private static StaticReferenceTypeAnalyzer Analyzer(Dictionary<int, MethodInstanceModel> calls) =>
        new(new Calls(calls), new Fields(), new SlotDeclaredTypeReader(new ArgumentTypeReader()), new PushedValueCounter(new Calls(calls)));

    // A body whose instructions sit one offset apart, with each instruction's entry stack height.
    private static (CilMethodBody Body, ValidatedControlFlowGraph Graph) Body(
        MethodInstanceModel? method,
        params (CilOperation Operation, CilOperand Operand, int Height)[] instructions) =>
        Body(method, [], instructions);

    private static (CilMethodBody Body, ValidatedControlFlowGraph Graph) Body(
        MethodInstanceModel? method,
        ImmutableArray<CilExceptionRegion> regions,
        params (CilOperation Operation, CilOperand Operand, int Height)[] instructions)
    {
        var body = new CilMethodBody(
            method?.Definition ?? Method(A, "Run", isStatic: true, CliTypeIdentity.FromStackKind(CliValueKind.Void)).Definition,
            2,
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            [.. instructions.Select((instruction, offset) =>
                new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = method,
            LocalSignatureTypes = method is null ? [A, B] : [MethodParameter, TypeParameter],
            ExceptionRegions = regions,
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return (body, new(
            graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, block => Stack(instructions[block.StartOffset].Height)),
            body.Instructions.ToImmutableDictionary(instruction => instruction.Offset,
                instruction => Stack(instructions[instruction.Offset].Height))));

        static ImmutableArray<CliValueKind> Stack(int height) =>
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, height)];
    }

    private static MethodInstanceModel Method(
        CliTypeIdentity owner, string name, bool isStatic, CliTypeIdentity returnType, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(returnType, [.. parameters]);
        return new(
            new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 2), name, isStatic, signature, 0),
            owner,
            [],
            signature);
    }

    private static FieldDefinitionModel Field() => new(FieldKey, new EntityKey(Assembly, 2), "Value", B, isStatic: false);

    private sealed class Calls(Dictionary<int, MethodInstanceModel> calls) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => calls.GetValueOrDefault(instruction.Offset);
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => Field();
    }
}
