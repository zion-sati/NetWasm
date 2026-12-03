// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A body's summary from shapes compiled code rarely carries: a reference copied between addresses, a box of a reference,
// a clone of the receiver, an await of a runtime-async call, and what the analysis cannot model (a call or constructor
// it cannot resolve, an instruction whose stack effect it does not know, an argument or local past the method's, a pop
// of an empty stack), each a source bounded by why the analysis stopped.
public sealed class ReceiverFlowSummarizerTests
{
    private static readonly AssemblyIdentity Assembly = new("Flow");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity ObjectReference = CliTypeIdentity.ManagedByReference(Object);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", false);
    private static readonly CliTypeIdentity SystemObject = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "Object", false);
    private static readonly CliTypeIdentity Helpers =
        CliTypeIdentity.Named(new("System.Private.CoreLib"), "System.Runtime.CompilerServices", "AsyncHelpers", false);

    // A copy from a local's address, and from a by-reference parameter's, flows from what those locations hold; a copy
    // from an array element's address, which has no node, is bounded.
    [Fact]
    public void AReferenceCopiedBetweenAddressesFlowsAndOneFromAnUnknownAddressIsBounded()
    {
        var copy = new CilOperand.TypeIdentity(Object);
        var summary = Summarize(Method("Copy", 1, true, Object, ObjectReference), [Object, Object], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), [Address]),
            (I(2, CilOperation.CopyObject, copy), [Address, Address]),
            (I(3, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(5, CilOperation.CopyObject, copy), [Address, Address]),
            (I(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(7, CilOperation.LoadNull), [Address]),
            (I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Address, Reference]),
            (I(9, CilOperation.LoadArrayElementAddress, copy), [Address, Reference, CliValueKind.I4]),
            (I(10, CilOperation.CopyObject, copy), [Address, Address]),
            (I(11, CilOperation.LoadNull), []),
            (I(12, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Local, Key.Index: 1 } &&
            edge.Target is { Kind: FlowNodeKind.Local, Index: 0 });
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node
        {
            Key: { Kind: FlowNodeKind.ReferentRead, Index: 0, Slot: (int)ReferentVariable.Parameter },
        } && edge.Target is { Kind: FlowNodeKind.Local, Index: 0 });
        Assert.Contains(summary.Edges, edge => Cause(edge) == "copy from an address of unknown origin");
    }

    [Fact]
    public void ABoxOfAReferenceIsTheReferenceAndACloneIsItsReceiver()
    {
        var clone = Method("MemberwiseClone", 2, false, Object, declaring: SystemObject);
        var summary = Summarize(Method("Clone", 1, false, Object), [], instruction => instruction.Offset == 4 ? clone : null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Box, new CilOperand.TypeIdentity(Object)), [Reference]),
            (I(2, CilOperation.Pop), [Reference]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(4, CilOperation.CallVirtual, new CilOperand.MethodInstance(clone)), [Reference]),
            (I(5, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Parameter, Key.Index: 0 } &&
            edge.Target.Kind is FlowNodeKind.Result or FlowNodeKind.Return);
    }

    [Fact]
    public void AnAwaitOfARuntimeAsyncCallIsThatMethodsReturnedValue()
    {
        var task = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System.Threading.Tasks", "Task`1", false);
        var callee = Method("Callee", 2, true, task);
        callee = callee with { Definition = callee.Definition with { IsRuntimeAsync = true } };
        var await = Method("Await", 3, true, Object, [task], Helpers);
        var summary = Summarize(Method("Caller", 1, true, Object), [], instruction => instruction.Offset switch
        {
            0 => callee,
            1 => await,
            _ => null,
        },
            (I(0, CilOperation.Call, new CilOperand.MethodInstance(callee)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(await)), [Reference]),
            (I(2, CilOperation.Return), [Reference]));

        Assert.Contains(callee, summary.Reached);
        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.AsyncReturn });
    }

    // An await of a task the method did not get from a runtime-async call is bounded; the task escapes.
    [Fact]
    public void AnAwaitOfAnotherTaskIsBounded()
    {
        var task = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System.Threading.Tasks", "Task`1", false);
        var await = Method("Await", 3, true, Object, [task], Helpers);
        var summary = Summarize(Method("Caller", 1, true, Object, task), [], instruction => instruction.Offset == 1 ? await : null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(await)), [Reference]),
            (I(2, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => Cause(edge) == "await of a task the analysis does not follow");
    }

    // A box names its type by any type operand; a field of a generic owner is its own node for each instance of the
    // owner; the address of a local the method does not declare is not a reference's.
    [Fact]
    public void TypeOperandsGenericFieldsAndUnknownLocalsAreRead()
    {
        var generic = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Fixtures", "Box`1", false), [Object]);
        var field = new FieldInstanceModel(new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000002), "Value",
            CliValueKind.ManagedReference, true), generic, Object);
        var summary = Summarize(Method("Mixed", 1, true, Object, Object), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Box, new CilOperand.ExactType(Object)), [Reference]),
            (I(2, CilOperation.Box, new CilOperand.Entity(new(Assembly, 0x02000001))), [Reference]),
            (I(3, CilOperation.StoreStaticField, new CilOperand.FieldInstance(field)), [Reference]),
            (I(4, CilOperation.LoadLocalAddress, new CilOperand.Index(9)), []),
            (I(5, CilOperation.Pop), [Address]),
            (I(6, CilOperation.LoadStaticField, new CilOperand.FieldInstance(field)), []),
            (I(7, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => edge.Target.Kind == FlowNodeKind.Field &&
            edge.Target.Owner.EndsWith(generic.CanonicalName, StringComparison.Ordinal));
    }

    // A reference left on the stack flows into the next block's entry slot. Two blocks that only feed each other alias
    // their slots in a cycle, which keeps its first node.
    [Fact]
    public void AStackSlotFlowsIntoItsSuccessorAndACycleOfSlotsKeepsItsFirstNode()
    {
        var summary = Summarize(Method("Carry", 1, true, Object, Object), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Branch, new CilOperand.BranchTarget(6)), [Reference]),
            (I(2, CilOperation.Nop), [Reference]),
            (I(3, CilOperation.Branch, new CilOperand.BranchTarget(4)), [Reference]),
            (I(4, CilOperation.Nop), [Reference]),
            (I(5, CilOperation.Branch, new CilOperand.BranchTarget(2)), [Reference]),
            (I(6, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Parameter } &&
            edge.Target.Kind == FlowNodeKind.Return);
    }

    // An instruction whose stack effect the analysis does not know, last in its block, leaves the next block's entry
    // slots bounded.
    [Fact]
    public void AnUnknownEffectAtABlocksEndBoundsItsSuccessor()
    {
        var summary = Summarize(Method("Unknown", 1, true, Object, Object), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadArgument, new CilOperand.Index(0)), [Reference]),
            (I(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)), [Reference, Reference]),
            (I(3, CilOperation.Call, new CilOperand.None()), [Reference]),
            (I(4, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => Cause(edge) == "unmodeled stack effect");
    }

    [Fact]
    public void WhatTheAnalysisCannotModelIsBoundedByWhy()
    {
        var unknown = Method("Unknown", 2, true, Object);
        var summary = Summarize(Method("Opaque", 1, true, Object), [], _ => null,
            (I(0, CilOperation.Call, new CilOperand.MethodInstance(unknown)), []),
            (I(1, CilOperation.Pop), [Reference]),
            (I(2, CilOperation.NewObject, new CilOperand.MethodInstance(unknown)), []),
            (I(3, CilOperation.Pop), [Reference]),
            (I(4, CilOperation.LoadArgument, new CilOperand.Index(5)), []),
            (I(5, CilOperation.Pop), [Reference]),
            (I(6, CilOperation.LoadLocal, new CilOperand.Index(9)), []),
            (I(7, CilOperation.Pop), [Reference]),
            (I(8, CilOperation.Pop), []),
            (I(9, CilOperation.LoadNull), []),
            (I(10, CilOperation.Box, new CilOperand.None()), [Reference]),
            (I(11, CilOperation.Pop), [Reference]),
            (I(12, CilOperation.LoadStaticField, new CilOperand.None()), []),
            (I(13, CilOperation.Pop), [Reference]),
            (I(14, CilOperation.LoadNull), []),
            (I(15, CilOperation.Call, new CilOperand.None()), [Reference]),
            (I(16, CilOperation.Branch, new CilOperand.BranchTarget(17)), [Reference]),
            (I(17, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => Cause(edge) == "unmodeled stack effect");
    }

    // The address of a ref local or of a by-reference parameter lets code the analysis does not follow point it
    // elsewhere: its reads are bounded by the element type.
    [Fact]
    public void TheAddressOfARefLocalOrByReferenceParameterBoundsItsReads()
    {
        var local = Summarize(Method("RefLocal", 1, true, Object), [ObjectReference], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Pop), [Address]),
            (I(2, CilOperation.LoadNull), []),
            (I(3, CilOperation.Return), [Reference]));
        var parameter = Summarize(Method("RefParameter", 2, true, Object, ObjectReference), [], _ => null,
            (I(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Pop), [Address]),
            (I(2, CilOperation.LoadNull), []),
            (I(3, CilOperation.Return), [Reference]));

        Assert.Contains(local.Edges, edge => Cause(edge) == "address of a ref local taken");
        Assert.Contains(parameter.Edges, edge => Cause(edge) == "address of a by-reference parameter taken");
    }

    // An address a block leaves for its successor after an instruction whose effect is not known, or at a stack height
    // the successor's entry does not have, is of unknown origin there; so is a reference at a height that differs.
    [Fact]
    public void AJoinTheBlockCannotMatchBoundsWhatItCarries()
    {
        var unknown = Summarize(Method("UnknownAddress", 1, true, Object, Object), [Object], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadArgument, new CilOperand.Index(0)), [Address]),
            (I(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)), [Address, Reference]),
            (I(3, CilOperation.Call, new CilOperand.None()), [Address]),
            (I(4, CilOperation.Pop), [Address]),
            (I(5, CilOperation.LoadNull), []),
            (I(6, CilOperation.Return), [Reference]));
        var addressHeight = Summarize(Method("AddressHeight", 1, true, Object), [Object], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), [Address]),
            (I(2, CilOperation.Branch, new CilOperand.BranchTarget(3)), [Address, Address]),
            (I(3, CilOperation.Pop), [Address]),
            (I(4, CilOperation.LoadNull), []),
            (I(5, CilOperation.Return), [Reference]));
        var referenceHeight = Summarize(Method("ReferenceHeight", 1, true, Object), [], _ => null,
            (I(0, CilOperation.LoadNull), []),
            (I(1, CilOperation.LoadNull), [Reference]),
            (I(2, CilOperation.Branch, new CilOperand.BranchTarget(3)), [Reference, Reference]),
            (I(3, CilOperation.Return), [Reference]));

        Assert.Contains(unknown.Edges, edge => Cause(edge) == "address at a join of unknown origin");
        Assert.Contains(addressHeight.Edges, edge => Cause(edge) == "address at a join of unknown origin");
        Assert.Contains(referenceHeight.Edges, edge => Cause(edge) == "stack height differs at a join");
    }

    // A compare-and-branch takes its two operands, so what is under them still flows on.
    [Fact]
    public void AnUnsignedCompareAndBranchTakesItsOperands()
    {
        var summary = Summarize(Method("Compare", 1, true, Object, Object), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.BranchIfLessThanOrEqualUnsigned, new CilOperand.BranchTarget(4)),
                [Reference, CliValueKind.I4, CliValueKind.I4]),
            (I(4, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Parameter } &&
            edge.Target.Kind == FlowNodeKind.Return);
        Assert.DoesNotContain(summary.Edges, edge => edge.Source is FlowSource.Top);
    }

    // A constrained call on a reference type reads the receiver through its address; an address the summary does not
    // know (an array element's) gives a receiver bounded by the constrained type.
    [Fact]
    public void AConstrainedCallThroughAnAddressOfUnknownOriginIsBounded()
    {
        var callee = Method("Describe", 2, false, Object);
        var array = new CilOperand.TypeIdentity(Object);
        var summary = Summarize(Method("Constrained", 1, true, Object), [], instruction => instruction.Offset == 4 ? callee : null,
            (I(0, CilOperation.LoadNull), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementAddress, array), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.Constrained, new CilOperand.TypeIdentity(Object)), [Address]),
            (I(4, CilOperation.CallVirtual, new CilOperand.MethodInstance(callee)), [Address]),
            (I(5, CilOperation.Return), [Reference]));

        Assert.Contains(summary.Edges, edge => Cause(edge) == "constrained call through an address of unknown origin");
    }

    [Fact]
    public void TheFactoryAndTheFingerprinterRejectMissingServices()
    {
        var calls = new Calls(static _ => null);
        var typeOperands = new TypeOperands();
        var fields = new NoFields();
        var delegates = new NoDelegates();
        var siteKeys = new SiteKeys();
        var runtimeFields = new NoRuntimeFields();
        var reflectionObjects = new NoReflectionObjects();

        Assert.Throws<ArgumentNullException>("calls", () => new ReceiverFlowSummarizerFactory(
            null!, typeOperands, fields, delegates, siteKeys, runtimeFields, reflectionObjects));
        Assert.Throws<ArgumentNullException>("typeOperands", () => new ReceiverFlowSummarizerFactory(
            calls, null!, fields, delegates, siteKeys, runtimeFields, reflectionObjects));
        Assert.Throws<ArgumentNullException>("fields", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, null!, delegates, siteKeys, runtimeFields, reflectionObjects));
        Assert.Throws<ArgumentNullException>("delegates", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, null!, siteKeys, runtimeFields, reflectionObjects));
        Assert.Throws<ArgumentNullException>("siteKeys", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, null!, runtimeFields, reflectionObjects));
        Assert.Throws<ArgumentNullException>("runtimeFields", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, null!, reflectionObjects));
        Assert.Throws<ArgumentNullException>("reflectionObjects", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, runtimeFields, null!));
        var factory = new ReceiverFlowSummarizerFactory(calls, typeOperands, fields, delegates, siteKeys, runtimeFields,
            reflectionObjects);
        Assert.Throws<ArgumentNullException>("isDispatchSite", () => factory.Create(null!));
        Assert.Throws<ArgumentNullException>("summarizers", () => new ReceiverFlowFingerprinter(null!));
    }

    private static string? Cause(FlowEdge edge) => edge.Source is FlowSource.Top top ? top.Bound.Cause : null;

    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Address = CliValueKind.ManagedAddress;

    // Each instruction with the stack kinds it starts with, as the typed stack validator records them.
    private static ReceiverFlowSummary Summarize(MethodInstanceModel method, CliTypeIdentity[] locals,
        Func<CilInstruction, MethodInstanceModel?> calls, params (CilInstruction Instruction, CliValueKind[] Entry)[] instructions)
    {
        var body = new CilMethodBody(method.Definition, 8, [.. locals.Select(local => local.StackKind)],
            [.. instructions.Select(item => item.Instruction)])
        {
            MethodInstance = method,
            LocalSignatureTypes = [.. locals],
        };
        var entries = instructions.ToImmutableDictionary(item => item.Instruction.Offset, item => item.Entry.ToImmutableArray());
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var managed = new ManagedMethodBody(method, new(graph, entries, entries));
        var summarizer = new ReceiverFlowSummarizer(new Calls(calls), new TypeOperands(), new NoFields(), new NoDelegates(),
            new SiteKeys(), static _ => false, new NoReachingStores(), new NoRuntimeFields(), new NoReflectionObjects());
        return summarizer.Summarize(managed);
    }

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static MethodInstanceModel Method(string name, int token, bool isStatic, CliTypeIdentity returns,
        CliTypeIdentity[]? parameters = null, CliTypeIdentity? declaring = null)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters ?? []]);
        return new(new(new(Assembly, token), new(Assembly, 0x02000001), name, isStatic, signature, 0), declaring ?? Owner, [], signature);
    }

    private static MethodInstanceModel Method(string name, int token, bool isStatic, CliTypeIdentity returns, CliTypeIdentity parameter) =>
        Method(name, token, isStatic, returns, [parameter]);

    private sealed class Calls(Func<CilInstruction, MethodInstanceModel?> calls) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => calls(instruction);
    }

    private sealed class TypeOperands : ITypeOperandResolver
    {
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => instruction.Operand switch
        {
            CilOperand.TypeIdentity type => type.Value,
            CilOperand.ExactType type => type.Value,
            _ => Object,
        };
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException("No field is read.");
    }

    private sealed class NoDelegates : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity type) => false;
    }

    private sealed class SiteKeys : IDispatchSiteKeyBuilder
    {
        public string Build(string caller, int offset) => $"{caller}@{offset}";
    }

    private sealed class NoReachingStores : IReachingLocalStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> locals) => null;
    }

    private sealed class NoRuntimeFields : IRuntimeWrittenFields
    {
        public bool IsWritten(FieldDefinitionModel field) => false;
    }

    private sealed class NoReflectionObjects : IReflectionObjectBounds
    {
        public CliTypeIdentity? Of(CilOperation operation) => null;
    }
}
