// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A body's summary from shapes compiled code rarely carries: a reference copied between addresses, a box of a reference,
// a clone of the receiver, an await of a runtime-async call, and what the analysis cannot model (a call or constructor
// it cannot resolve, an instruction whose stack effect it does not know, an argument or local past the method's, a pop
// of an empty stack), each a source bounded by why the analysis stopped.
public sealed partial class ReceiverFlowSummarizerTests
{
    private static readonly AssemblyIdentity Assembly = new("Flow");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity ObjectReference = CliTypeIdentity.ManagedByReference(Object);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", false);
    private static readonly CliTypeIdentity SystemObject = CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Object", false);
    private static readonly CliTypeIdentity Helpers =
        CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Runtime.CompilerServices", "AsyncHelpers", false);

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

    // A handler starts with the exception it caught, of a type the body does not say, whatever branches back there with a
    // reference of its own.
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void AHandlersExceptionIsBoundedWhateverBranchesToItsStart(int target)
    {
        var summary = Summarize(Method("Handler", 1, true, Object, Object), [], _ => null, static _ => false, null,
            [
                (I(0, CilOperation.Leave, new CilOperand.BranchTarget(7)), []),
                (I(1, CilOperation.Pop), [Reference]),
                (I(2, CilOperation.LoadNull), []),
                (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), [Reference]),
                (I(4, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(target)), [Reference, Reference]),
                (I(5, CilOperation.Pop), [Reference]),
                (I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)), []),
                (I(7, CilOperation.LoadNull), []),
                (I(8, CilOperation.Return), [Reference]),
            ],
            new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 1, 1, 6, new(Assembly, 0x02000002), null));

        Assert.Single(summary.Edges, edge => Cause(edge) == "exception handler entry");
    }

    // The calls, the methods reached and the function addresses that escape in code a comparison with typeof guards are
    // held with that comparison's group; the rest of the body's are the summary's own.
    [Fact]
    public void WhatGuardedCodeAddsIsHeldWithItsGroup()
    {
        var plain = Method("Plain", 2, true, Object);
        var held = Method("Held", 3, true, Object);
        var area = Method("Area", 4, false, Object);
        var target = Method("Target", 5, true, Void);
        var summary = Summarize(Method("Guards", 1, true, Object, Object), [], instruction => instruction.Offset switch
            {
                0 => plain,
                2 => held,
                5 => area,
                7 => target,
                _ => null,
            },
            static key => key.EndsWith("@5", StringComparison.Ordinal),
            new Dictionary<int, int> { [2] = 0, [3] = 0, [5] = 1, [6] = 1, [7] = 1, [8] = 1 },
            [
                (I(0, CilOperation.Call, new CilOperand.MethodInstance(plain)), []),
                (I(1, CilOperation.Pop), [Reference]),
                (I(2, CilOperation.Call, new CilOperand.MethodInstance(held)), []),
                (I(3, CilOperation.Pop), [Reference]),
                (I(4, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
                (I(5, CilOperation.CallVirtual, new CilOperand.MethodInstance(area)), [Reference]),
                (I(6, CilOperation.Pop), [Reference]),
                (I(7, CilOperation.LoadFunction, new CilOperand.MethodInstance(target)), []),
                (I(8, CilOperation.StoreStaticField, new CilOperand.None()), [NativeInt]),
                (I(9, CilOperation.LoadNull), []),
                (I(10, CilOperation.Return), [Reference]),
            ]);

        Assert.Equal([plain], summary.Reached);
        Assert.Equal([(0, held), (1, area)], summary.GuardedReached);
        Assert.Empty(summary.Sites);
        var (group, site) = Assert.Single(summary.GuardedSites);
        Assert.Equal((1, FlowSiteKind.Dispatch, area), (group, site.Kind, site.Declaration));
        Assert.Empty(summary.AddressEscapes);
        Assert.Equal([(1, target)], summary.GuardedEscapes);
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

    // Unsafe.As<T>(object) is its argument, which the caller claims is a T: the result is the argument's node, recorded as
    // reinterpreted. A program's own Unsafe, such as a polyfill, is an ordinary call whose As does whatever it wrote.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnsafeAsOfAnObjectIsItsArgumentReinterpreted(bool coreLib)
    {
        var signature = new MethodSignatureModel(Object, [Object]);
        var asObject = new MethodInstanceModel(new(new(Assembly, 2), new(Assembly, 0x02000003), "As", true, signature, 1),
            UnsafeIn(coreLib), [Owner], signature);
        var summary = Summarize(Method("View", 1, true, Object, Object), [], instruction => instruction.Offset == 1 ? asObject : null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Call, new CilOperand.MethodInstance(asObject)), [Reference]),
            (I(2, CilOperation.Return), [Reference]));

        Assert.Equal(coreLib, summary.Reinterpretations.Any(reinterpretation => reinterpretation.Item1 == Owner));
    }

    // Unsafe's results are what the caller claims, not what was stored, so an array one of its methods returns bounds its
    // elements by nothing; a program's own Unsafe, such as a polyfill, returns what it stored, so the array's declared
    // element type bounds them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArrayUnsafeReturnsBoundsItsElementsOnlyWhenTheProgramWroteUnsafe(bool coreLib)
    {
        var items = CliTypeIdentity.SzArray(Owner);
        var signature = new MethodSignatureModel(items, []);
        var made = new MethodInstanceModel(new(new(Assembly, 2), new(Assembly, 0x02000003), "Items", true, signature, 0),
            UnsafeIn(coreLib), [], signature);
        var summary = Summarize(Method("Read", 1, true, Object), [], instruction => instruction.Offset == 0 ? made : null,
            (I(0, CilOperation.Call, new CilOperand.MethodInstance(made)), []),
            (I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Reference]),
            (I(2, CilOperation.LoadArrayElementReference), [Reference, CliValueKind.I4]),
            (I(3, CilOperation.Return), [Reference]));

        var element = Assert.Single(summary.Edges, edge => Cause(edge) == "array element");
        Assert.Equal(coreLib ? [] : [Owner], ((FlowSource.Top)element.Source).Bound.Types);
    }

    private static CliTypeIdentity UnsafeIn(bool coreLib) => CliTypeIdentity.Named(
        coreLib ? new AssemblyIdentity(CoreLibrary.Name) : Assembly, "System.Runtime.CompilerServices", "Unsafe", false);

    [Fact]
    public void AnAwaitOfARuntimeAsyncCallIsThatMethodsReturnedValue()
    {
        var task = CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Threading.Tasks", "Task`1", false);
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

    // Combine's result invokes both delegates' targets; what Remove and RemoveAll take away flows nowhere the analysis follows.
    [Theory]
    [InlineData("Combine", 2)]
    [InlineData("Remove", 1)]
    [InlineData("RemoveAll", 1)]
    public void ACombinedDelegateIsBothItsOperandsAndARemainderTheFirst(string name, int operands)
    {
        var type = CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Delegate", false);
        var combine = Method(name, 2, true, type, [type, type], type);
        var summary = Summarize(Method("Caller", 1, true, type, [type, type]), [],
            instruction => instruction.Offset == 2 ? combine : null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadArgument, new CilOperand.Index(1)), [Reference]),
            (I(2, CilOperation.Call, new CilOperand.MethodInstance(combine)), [Reference, Reference]),
            (I(3, CilOperation.Return), [Reference]));

        var flowing = summary.Edges.Where(static edge => edge.Target.Kind == FlowNodeKind.Result)
            .Select(static edge => edge.Source).OfType<FlowSource.Node>().Select(static node => node.Key.Index).Distinct().Order();
        Assert.Equal(Enumerable.Range(0, operands), flowing);
    }

    // An await of a task the method did not get from a runtime-async call is bounded; the task escapes.
    [Fact]
    public void AnAwaitOfAnotherTaskIsBounded()
    {
        var task = CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Threading.Tasks", "Task`1", false);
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

    // An address of references plus or minus a number (Unsafe.Subtract's body) is an address of the same locations'
    // neighbors: a by-reference return of it reads and stores what the parameter's locations hold. The difference of two
    // addresses is a number, not an address.
    [Fact]
    public void AnOffsetAddressOfReferencesIsItsLocationsAddress()
    {
        var nint = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
        var back = Method("Back", 40, true, ObjectReference, [ObjectReference, nint]);
        var offset = Summarize(back, [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadArgument, new CilOperand.Index(1)), [Address]),
            (I(2, CilOperation.Subtract), [Address, NativeInt]),
            (I(3, CilOperation.Return), [Address]));
        var distance = Summarize(Method("Distance", 41, true, ObjectReference, [ObjectReference, ObjectReference]), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadArgument, new CilOperand.Index(1)), [Address]),
            (I(2, CilOperation.Subtract), [Address, Address]),
            (I(3, CilOperation.Return), [Address]));

        Assert.Contains(offset.Edges, edge => edge.Source is FlowSource.Node
        {
            Key: { Kind: FlowNodeKind.ReferentRead, Index: 0, Slot: (int)ReferentVariable.Parameter },
        } && edge.Target == FlowNodeKey.ReferentRead(ReferentVariable.Return, back.CanonicalName));
        Assert.Contains((FlowNodeKey.ReferentWrite(ReferentVariable.Return, back.CanonicalName),
            FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, back.CanonicalName, 0), (FlowContainer?)null), offset.Locations);
        Assert.DoesNotContain(offset.Edges, edge => Cause(edge) == "by-reference variable assigned an address of unknown origin");
        Assert.Contains(distance.Edges, edge => Cause(edge) == "by-reference variable assigned an address of unknown origin");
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
        var identities = new NoTypeIdentities();
        var inlineArrays = new InlineArrays();
        var placed = new Placed([]);

        Assert.Throws<ArgumentNullException>("calls", () => new ReceiverFlowSummarizerFactory(
            null!, typeOperands, fields, delegates, siteKeys, runtimeFields, reflectionObjects, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("typeOperands", () => new ReceiverFlowSummarizerFactory(
            calls, null!, fields, delegates, siteKeys, runtimeFields, reflectionObjects, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("fields", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, null!, delegates, siteKeys, runtimeFields, reflectionObjects, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("delegates", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, null!, siteKeys, runtimeFields, reflectionObjects, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("siteKeys", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, null!, runtimeFields, reflectionObjects, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("runtimeFields", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, null!, reflectionObjects, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("reflectionObjects", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, runtimeFields, null!, identities, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("typeIdentities", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, runtimeFields, reflectionObjects, null!, inlineArrays, placed));
        Assert.Throws<ArgumentNullException>("inlineArrays", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, runtimeFields, reflectionObjects, identities, null!, placed));
        Assert.Throws<ArgumentNullException>("placedReferences", () => new ReceiverFlowSummarizerFactory(
            calls, typeOperands, fields, delegates, siteKeys, runtimeFields, reflectionObjects, identities, inlineArrays, null!));
        var factory = new ReceiverFlowSummarizerFactory(calls, typeOperands, fields, delegates, siteKeys, runtimeFields,
            reflectionObjects, identities, inlineArrays, placed);
        Assert.Throws<ArgumentNullException>("isDispatchSite", () => factory.Create(null!));
        var droppedLoads = new DroppedLoadFinder();
        var addressCalls = new AddressCallClassifier();
        var addressUses = new AddressUseResolver(new AddressMemoryFinder());
        ReceiverFlowSummarizer Summarizer(IReceiverFlowInlineArrays? arrays, IDroppedLoadFinder? dropped, IAddressCallClassifier? addressed,
            IAddressUseResolver? used, IPlacedReferenceReader? placedReferences) => new(calls, typeOperands, fields, delegates, siteKeys, static _ => false, new NoReachingStores(),
            runtimeFields, reflectionObjects, identities, arrays!, dropped!, addressed!, used!, placedReferences!);
        Assert.Throws<ArgumentNullException>("inlineArrays", () => Summarizer(null, droppedLoads, addressCalls, addressUses, placed));
        Assert.Throws<ArgumentNullException>("droppedLoads", () => Summarizer(inlineArrays, null, addressCalls, addressUses, placed));
        Assert.Throws<ArgumentNullException>("addressCalls", () => Summarizer(inlineArrays, droppedLoads, null, addressUses, placed));
        Assert.Throws<ArgumentNullException>("placedReferences", () => Summarizer(inlineArrays, droppedLoads, addressCalls, addressUses, null));
        Assert.Throws<ArgumentNullException>("addressUses", () => Summarizer(inlineArrays, droppedLoads, addressCalls, null, placed));
        Assert.Throws<ArgumentNullException>("summarizers", () => new ReceiverFlowFingerprinter(null!));
    }

    // A struct's address turned into a pointer, a struct read or written through a pointer (or through a pointer's
    // arithmetic), and a pointer given a by-reference place are views of memory as that struct; a struct read through
    // a reference or an object, or a pointer turned into a reference to a reference, is none.
    [Fact]
    public void StructsReachedThroughPointersAreViewed()
    {
        var other = CliTypeIdentity.Named(Assembly, "Fixtures", "Other", true);
        var third = CliTypeIdentity.Named(Assembly, "Fixtures", "Third", true);
        var fourth = CliTypeIdentity.Named(Assembly, "Fixtures", "Fourth", true);
        var fifth = CliTypeIdentity.Named(Assembly, "Fixtures", "Fifth", true);
        var sixth = CliTypeIdentity.Named(Assembly, "Fixtures", "Sixth", true);
        var pointer = CliTypeIdentity.UnmanagedPointer(other);
        var reference = CliTypeIdentity.ManagedByReference(sixth);
        var g = FieldOf(other, "G", 0x04000001, Object);
        var h = FieldOf(sixth, "H", 0x04000002, Object);
        var summary = Summarize(Method("Views", 1, true, CliTypeIdentity.ManagedByReference(fifth), [pointer, reference]),
            [Pair, CliTypeIdentity.ManagedByReference(third), CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)], _ => null,
            (I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), []),
            (I(1, CilOperation.ConvertNativeUInt), [Address]),
            (I(2, CilOperation.Pop), [NativeInt]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadField, g), [NativeInt]),
            (I(5, CilOperation.Pop), [Reference]),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)), [NativeInt]),
            (I(8, CilOperation.Add), [NativeInt, CliValueKind.I4]),
            (I(9, CilOperation.LoadObject, new CilOperand.TypeIdentity(fourth)), [NativeInt]),
            (I(10, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(11, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(12, CilOperation.LoadField, h), [Address]),
            (I(13, CilOperation.Pop), [Reference]),
            (I(14, CilOperation.LoadLocal, new CilOperand.Index(2)), []),
            (I(15, CilOperation.StoreLocal, new CilOperand.Index(1)), [NativeInt]),
            (I(16, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(17, CilOperation.Return), [NativeInt]));

        Assert.Equal([Pair, other, fourth, third, fifth], summary.Views);
    }

    // A struct read or written through an address whose static type names another element type (a by-reference
    // parameter's, a by-reference local's, a call's by-reference result, a modified one's) is viewed there, and so is
    // the struct the address names; a struct read through an address of its own type, a field of the struct an address
    // names, or a struct read through an address of a generic parameter's type, is not.
    [Fact]
    public void StructsReachedThroughAddressesOfAnotherTypeAreViewed()
    {
        var other = CliTypeIdentity.Named(Assembly, "Fixtures", "Other", true);
        var third = CliTypeIdentity.Named(Assembly, "Fixtures", "Third", true);
        var fourth = CliTypeIdentity.Named(Assembly, "Fixtures", "Fourth", true);
        var fifth = CliTypeIdentity.Named(Assembly, "Fixtures", "Fifth", true);
        var sixth = CliTypeIdentity.Named(Assembly, "Fixtures", "Sixth", true);
        var seventh = CliTypeIdentity.Named(Assembly, "Fixtures", "Seventh", true);
        var g = FieldOf(fifth, "G", 0x04000001, Object);
        var h = FieldOf(sixth, "H", 0x04000002, Object);
        var eighth = CliTypeIdentity.Named(Assembly, "Fixtures", "Eighth", true);
        var inAttribute = CliTypeIdentity.Named(Assembly, "System.Runtime.InteropServices", "InAttribute", false);
        var located = Method("Located", 2, true, CliTypeIdentity.ManagedByReference(seventh), []);
        var summary = Summarize(Method("Views", 1, true, Void,
                [CliTypeIdentity.ManagedByReference(other), CliTypeIdentity.ManagedByReference(fifth),
                    CliTypeIdentity.Modified(CliTypeIdentity.ManagedByReference(
                        CliTypeIdentity.Modified(eighth, inAttribute, isRequired: true)), inAttribute, isRequired: true)]),
            [CliTypeIdentity.ManagedByReference(third), CliTypeIdentity.ManagedByReference(CliTypeIdentity.GenericParameter(false, 0))],
            instruction => instruction.Offset == 12 ? located : null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadObject, new CilOperand.TypeIdentity(fourth)), [Address]),
            (I(2, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(fifth)), [Address]),
            (I(5, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(7, CilOperation.LoadField, g), [Address]),
            (I(8, CilOperation.Pop), [Reference]),
            (I(9, CilOperation.LoadLocal, new CilOperand.Index(0)), []),
            (I(10, CilOperation.LoadField, h), [Address]),
            (I(11, CilOperation.Pop), [Reference]),
            (I(12, CilOperation.Call, new CilOperand.MethodInstance(located)), []),
            (I(13, CilOperation.LoadObject, new CilOperand.TypeIdentity(fourth)), [Address]),
            (I(14, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(15, CilOperation.LoadArgument, new CilOperand.Index(2)), []),
            (I(16, CilOperation.LoadObject, new CilOperand.TypeIdentity(fourth)), [Address]),
            (I(17, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(18, CilOperation.LoadLocal, new CilOperand.Index(1)), []),
            (I(19, CilOperation.LoadObject, new CilOperand.TypeIdentity(fourth)), [Address]),
            (I(20, CilOperation.Pop), [CliValueKind.ValueType]),
            (I(21, CilOperation.Return), []));

        Assert.Equal([fourth, other, sixth, third, seventh, eighth], summary.Views);
    }

    // A box of a value type and a new array are objects the program makes, listed whether or not an edge carries them
    // (stored only in an array's elements, they are carried by none); a box of a reference makes nothing.
    [Fact]
    public void BoxesOfValuesAndNewArraysAreAllocated()
    {
        var summary = Summarize(Method("Make", 1, true, Void, Object), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.Box, new CilOperand.TypeIdentity(Object)), [Reference]),
            (I(2, CilOperation.Pop), [Reference]),
            (I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), []),
            (I(4, CilOperation.Box, new CilOperand.TypeIdentity(Pair)), [CliValueKind.I4]),
            (I(5, CilOperation.Pop), [Reference]),
            (I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), []),
            (I(7, CilOperation.NewArray, new CilOperand.TypeIdentity(Pair)), [CliValueKind.I4]),
            (I(8, CilOperation.Pop), [Reference]),
            (I(9, CilOperation.Return), []));

        Assert.Equal([Pair, CliTypeIdentity.SzArray(Pair)], summary.Allocated);
    }

    // An escaping address of a reference field may be offset to its neighbors: the summary lists the field with the type
    // that declares it (its statics, for a static field). A field's address assigned to a by-reference parameter is that
    // variable's location, a by-reference variable assigned to another is the other's, and an escaping by-reference
    // variable is an offset of its own.
    [Fact]
    public void EscapingFieldAddressesAndTheirVariablesAreListed()
    {
        var a = FieldOf(Holder, "A", 0x04000003, Object);
        var b = FieldOf(Holder, "B", 0x04000005, Object);
        var shared = FieldOf(Holder, "Shared", 0x04000004, Object, isStatic: true);
        var take = Method("Take", 2, true, CliTypeIdentity.FromStackKind(CliValueKind.Void), [ObjectReference]);
        var caller = Method("Offsets", 1, true, CliTypeIdentity.FromStackKind(CliValueKind.Void), [Holder, ObjectReference]);
        var summary = Summarize(caller, [], instruction => instruction.Offset is 2 or 12 ? take : null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadFieldAddress, a), [Reference]),
            (I(2, CilOperation.Call, new CilOperand.MethodInstance(take)), [Address]),
            (I(3, CilOperation.LoadStaticFieldAddress, shared), []),
            (I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address]),
            (I(5, CilOperation.Add), [Address, CliValueKind.I4]),
            (I(6, CilOperation.Pop), [Address]),
            (I(7, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Address]),
            (I(9, CilOperation.Add), [Address, CliValueKind.I4]),
            (I(10, CilOperation.Pop), [Address]),
            (I(11, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(12, CilOperation.Call, new CilOperand.MethodInstance(take)), [Address]),
            (I(13, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(14, CilOperation.LoadFieldAddress, b), [Reference]),
            (I(15, CilOperation.ConvertNativeUInt), [Address]),
            (I(16, CilOperation.Pop), [NativeInt]),
            (I(17, CilOperation.Return), []));

        var takes = FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, take.CanonicalName);
        var own = FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, caller.CanonicalName, 1);
        Assert.Contains((takes, ReceiverFlowFieldKeys.Of(a.Value.Definition.Key, Holder), new FlowContainer(Holder, false)),
            summary.Locations);
        Assert.Contains((takes, own, (FlowContainer?)null), summary.Locations);
        Assert.Contains((ReceiverFlowFieldKeys.Of(shared.Value.Definition.Key, Holder), new FlowContainer(Holder, true)),
            summary.Offsets);
        Assert.Contains((own, (FlowContainer?)null), summary.Offsets);
        Assert.Contains((ReceiverFlowFieldKeys.Of(b.Value.Definition.Key, Holder), new FlowContainer(Holder, false)),
            summary.Offsets);
    }

    // Naming a field of an explicit layout, by a load, a store or its address, gives each reference that shares an address
    // anything of their type, or any object where their types differ, once for the body.
    [Theory]
    [InlineData(CilOperation.LoadField, true)]
    [InlineData(CilOperation.LoadFieldAddress, true)]
    [InlineData(CilOperation.StoreField, true)]
    [InlineData(CilOperation.StoreField, false)]
    public void NamingAnExplicitLayoutsFieldOpensTheReferencesOfOneAddress(CilOperation operation, bool sameType)
    {
        var declared = sameType ? String : Object;
        var own = FieldOf(Holder, "Own", 0x04000003, declared).Value.Definition with { ExplicitOffset = 0 };
        var inner = FieldOf(Pair, "Inner", 0x04000004, String).Value.Definition;
        var last = FieldOf(Items, "Last", 0x04000005, declared).Value.Definition;
        var operand = new CilOperand.FieldInstance(new(own, Holder, Object));
        CliValueKind[] entry = operation == CilOperation.StoreField ? [Reference, Reference] : [Reference];
        var body = new List<(CilInstruction, CliValueKind[])>();
        for (var at = 0; at < 8; at += 4)
        {
            body.Add((I(at, CilOperation.LoadArgument, new CilOperand.Index(0)), []));
            body.Add((I(at + 1, operation == CilOperation.StoreField ? CilOperation.LoadNull : CilOperation.Nop), [Reference]));
            body.Add((I(at + 2, operation, operand), entry));
            body.Add((I(at + 3, operation == CilOperation.StoreField ? CilOperation.Nop : CilOperation.Pop),
                operation == CilOperation.StoreField ? [] : [operation == CilOperation.LoadField ? Reference : Address]));
        }
        body.Add((I(8, CilOperation.Return), []));

        var summary = Summarize(Method("Shared", 1, true, CliTypeIdentity.FromStackKind(CliValueKind.Void), Holder), [], _ => null,
            static _ => false, null, [new(own, Holder, declared), new(inner, Pair, String), new(last, Items, declared)], [.. body], []);

        foreach (var field in new[] { ReceiverFlowFieldKeys.Of(own.Key, Holder), ReceiverFlowFieldKeys.Of(inner.Key, Pair), ReceiverFlowFieldKeys.Of(last.Key, Items) })
        {
            var open = Assert.Single(summary.Edges, edge => edge.Target == field && edge.TargetType == declared && Cause(edge) == "explicit-layout field");
            Assert.Equal([declared], Assert.IsType<FlowSource.Top>(open.Source).Bound.Types);
            Assert.DoesNotContain(summary.Edges, edge => edge.Source is FlowSource.Node source && source.Key == field && edge.Target.Kind == FlowNodeKind.Field);
        }
    }

    // What is stored through the address of a field that shares its address flows into the field; the address of another
    // field of an explicit layout is not followed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheAddressOfASharedFieldIsFollowed(bool shared)
    {
        var first = FieldOf(Holder, "First", 0x04000003, Object).Value.Definition with { ExplicitOffset = 0 };
        var second = FieldOf(Holder, "Second", 0x04000004, Object).Value.Definition with { ExplicitOffset = 0 };
        var summary = Summarize(Method("Stored", 1, true, CliTypeIdentity.FromStackKind(CliValueKind.Void), [Holder, Object]), [], _ => null,
            static _ => false, null, shared ? [new(first, Holder, Object), new(second, Holder, Object)] : null,
            [
                (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
                (I(1, CilOperation.LoadFieldAddress, new CilOperand.FieldInstance(new(first, Holder, Object))), [Reference]),
                (I(2, CilOperation.LoadArgument, new CilOperand.Index(1)), [Address]),
                (I(3, CilOperation.StoreObject, new CilOperand.TypeIdentity(Object)), [Address, Reference]),
                (I(4, CilOperation.Return), []),
            ], []);

        Assert.Equal(shared, summary.Edges.Any(edge => edge.Source is FlowSource.Node { Key.Kind: FlowNodeKind.Parameter } &&
            edge.Target == ReceiverFlowFieldKeys.Of(first.Key, Holder)));
    }

    // A number's field, or a struct's, has no node: loads, stores and addresses of it add no edge, whether the class places
    // its own fields or not.
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void AFieldThatHoldsNoReferenceHasNoNode(int? offset)
    {
        CilOperand.FieldInstance Placed(string name, int token, CliTypeIdentity type)
        {
            var field = FieldOf(Holder, name, token, type).Value;
            return new(new(field.Definition with { ExplicitOffset = offset }, Holder, type));
        }
        var count = Placed("Count", 0x04000003, Int32);
        var pair = Placed("Pair", 0x04000004, Pair);
        var summary = Summarize(Method("Numbers", 1, true, CliTypeIdentity.FromStackKind(CliValueKind.Void), Holder), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadField, count), [Reference]),
            (I(2, CilOperation.Pop), [CliValueKind.I4]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), [Reference]),
            (I(5, CilOperation.StoreField, count), [Reference, CliValueKind.I4]),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(7, CilOperation.LoadFieldAddress, count), [Reference]),
            (I(8, CilOperation.Pop), [Address]),
            (I(9, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(10, CilOperation.LoadFieldAddress, pair), [Reference]),
            (I(11, CilOperation.Pop), [Address]),
            (I(12, CilOperation.Return), []));

        Assert.DoesNotContain(summary.Edges, static edge => edge.Target.Kind == FlowNodeKind.Field);
    }

    // A field instruction whose operand names no field reads and stores nothing the flow follows, and views nothing
    // even through a pointer.
    [Fact]
    public void AFieldInstructionThatNamesNoFieldViewsNothing()
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(Pair);
        var summary = Summarize(Method("Unnamed", 1, true, Void, [pointer]), [], _ => null,
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(1, CilOperation.LoadField), [NativeInt]),
            (I(2, CilOperation.Pop), [Reference]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(4, CilOperation.LoadNull), [NativeInt]),
            (I(5, CilOperation.StoreField), [NativeInt, Reference]),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(7, CilOperation.LoadFieldAddress), [NativeInt]),
            (I(8, CilOperation.Pop), [Address]),
            (I(9, CilOperation.Return), []));

        Assert.Empty(summary.Views);
        Assert.Empty(summary.Offsets);
    }

    // An address of a value the flow does not follow (a value-type field's, a by-reference variable's of such a value)
    // given a by-reference place is a location an offset of that place may reach: a call's parameter, a dispatched
    // call's argument, a constructor's parameter, a local, an argument, a return and a join's entry.
    [Fact]
    public void AddressesOfValuesTheFlowDoesNotFollowAreLocated()
    {
        var count = FieldOf(Holder, "Count", 0x04000005, Int32);
        var take = Method("Take", 3, true, Void, [IntReference]);
        var dispatched = Method("Dispatched", 4, false, Void, [IntReference]);
        var constructor = Method(".ctor", 5, false, Void, [IntReference], Holder);
        var give = Method("Give", 6, true, IntReference);
        var caller = Method("Locations", 1, true, IntReference, [IntReference, Holder]);
        var summary = Summarize(caller, [IntReference], instruction => instruction.Offset switch
            {
                2 or 13 or 22 => take,
                5 => dispatched,
                7 => constructor,
                23 => give,
                _ => null,
            },
            static key => key.EndsWith("@5", StringComparison.Ordinal),
            (I(0, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(1, CilOperation.LoadFieldAddress, count), [Reference]),
            (I(2, CilOperation.Call, new CilOperand.MethodInstance(take)), [Address]),
            (I(3, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(4, CilOperation.LoadArgument, new CilOperand.Index(0)), [Reference]),
            (I(5, CilOperation.CallVirtual, new CilOperand.MethodInstance(dispatched)), [Reference, Address]),
            (I(6, CilOperation.LoadArgument, new CilOperand.Index(0)), []),
            (I(7, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)), [Address]),
            (I(8, CilOperation.Pop), [Reference]),
            (I(9, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(10, CilOperation.LoadFieldAddress, count), [Reference]),
            (I(11, CilOperation.StoreLocal, new CilOperand.Index(0)), [Address]),
            (I(12, CilOperation.LoadLocal, new CilOperand.Index(0)), []),
            (I(13, CilOperation.Call, new CilOperand.MethodInstance(take)), [Address]),
            (I(14, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(15, CilOperation.LoadFieldAddress, count), [Reference]),
            (I(16, CilOperation.StoreArgument, new CilOperand.Index(0)), [Address]),
            (I(17, CilOperation.LoadArgument, new CilOperand.Index(1)), []),
            (I(18, CilOperation.LoadFieldAddress, count), [Reference]),
            (I(19, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), [Address]),
            (I(20, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(22)), [Address, CliValueKind.I4]),
            (I(21, CilOperation.Nop), [Address]),
            (I(22, CilOperation.Call, new CilOperand.MethodInstance(take)), [Address]),
            (I(23, CilOperation.Call, new CilOperand.MethodInstance(give)), []),
            (I(24, CilOperation.Return), [Address]));

        var field = ReceiverFlowFieldKeys.Of(count.Value.Definition.Key, Holder);
        var holder = (FlowContainer?)new FlowContainer(Holder, false);
        var takes = FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, take.CanonicalName);
        var parameter = FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, caller.CanonicalName);
        var local = FlowNodeKey.ReferentWrite(ReferentVariable.Local, caller.CanonicalName);
        Assert.Contains((takes, field, holder), summary.Locations);
        Assert.Contains((FlowNodeKey.ReferentWrite(ReferentVariable.SiteArgument, caller.CanonicalName + "@5"), parameter,
            (FlowContainer?)null), summary.Locations);
        Assert.Contains((FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, constructor.CanonicalName, 1), parameter,
            (FlowContainer?)null), summary.Locations);
        Assert.Contains((local, field, holder), summary.Locations);
        Assert.Contains((takes, local, (FlowContainer?)null), summary.Locations);
        Assert.Contains((parameter, field, holder), summary.Locations);
        Assert.Contains((FlowNodeKey.ReferentWrite(ReferentVariable.Return, caller.CanonicalName),
            FlowNodeKey.ReferentWrite(ReferentVariable.Return, give.CanonicalName), (FlowContainer?)null), summary.Locations);
        Assert.Contains(summary.Locations, item => item.Variable.Slot == (int)ReferentVariable.StackEntry &&
            item.Location == field && item.Container == holder);
        Assert.Contains(summary.Locations, item => item.Variable == takes &&
            item.Location.Slot == (int)ReferentVariable.StackEntry);
    }

    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity IntReference = CliTypeIdentity.ManagedByReference(Int32);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixtures", "Pair", true);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixtures", "Holder", false);

    private static CilOperand.FieldInstance FieldOf(CliTypeIdentity declaring, string name, int token, CliTypeIdentity type,
        bool isStatic = false) =>
        new(new FieldInstanceModel(new FieldDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, type, isStatic),
            declaring, type));

    private static string? Cause(FlowEdge edge) => edge.Source is FlowSource.Top top ? top.Bound.Cause : null;

    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Address = CliValueKind.ManagedAddress;
    private const CliValueKind NativeInt = CliValueKind.NativeInt;

    // Each instruction with the stack kinds it starts with, as the typed stack validator records them.
    private static ReceiverFlowSummary Summarize(MethodInstanceModel method, CliTypeIdentity[] locals,
        Func<CilInstruction, MethodInstanceModel?> calls, params (CilInstruction Instruction, CliValueKind[] Entry)[] instructions) =>
        Summarize(method, locals, calls, static _ => false, instructions);

    private static ReceiverFlowSummary Summarize(MethodInstanceModel method, CliTypeIdentity[] locals,
        Func<CilInstruction, MethodInstanceModel?> calls, Func<string, bool> isDispatchSite,
        params (CilInstruction Instruction, CliValueKind[] Entry)[] instructions) =>
        Summarize(method, locals, calls, isDispatchSite, null, instructions);

    private static ReceiverFlowSummary Summarize(MethodInstanceModel method, CliTypeIdentity[] locals,
        Func<CilInstruction, MethodInstanceModel?> calls, Func<string, bool> isDispatchSite,
        IReadOnlyDictionary<int, int>? guarded, (CilInstruction Instruction, CliValueKind[] Entry)[] instructions,
        params CilExceptionRegion[] regions) => Summarize(method, locals, calls, isDispatchSite, guarded, null, instructions, regions);

    private static ReceiverFlowSummary Summarize(MethodInstanceModel method, CliTypeIdentity[] locals,
        Func<CilInstruction, MethodInstanceModel?> calls, Func<string, bool> isDispatchSite,
        IReadOnlyDictionary<int, int>? guarded, PlacedReference[]? placed,
        (CilInstruction Instruction, CliValueKind[] Entry)[] instructions, CilExceptionRegion[] regions)
    {
        var body = new CilMethodBody(method.Definition, 8, [.. locals.Select(local => local.StackKind)],
            [.. instructions.Select(item => item.Instruction)])
        {
            MethodInstance = method,
            LocalSignatureTypes = [.. locals],
            ExceptionRegions = [.. regions],
        };
        var entries = instructions.ToImmutableDictionary(item => item.Instruction.Offset, item => item.Entry.ToImmutableArray());
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var managed = new ManagedMethodBody(method, new(graph, entries, entries));
        var summarizer = new ReceiverFlowSummarizer(new Calls(calls), new TypeOperands(), new NoFields(), new NoDelegates(),
            new SiteKeys(), isDispatchSite, new NoReachingStores(), new NoRuntimeFields(), new NoReflectionObjects(),
            new NoTypeIdentities(), new InlineArrays(), new DroppedLoadFinder(), new AddressCallClassifier(),
            new AddressUseResolver(new AddressMemoryFinder()), new Placed(placed ?? []));
        return summarizer.Summarize(managed, guarded);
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

    // One group of references at one address, for every type.
    private sealed class Placed(PlacedReference[] group) : IPlacedReferenceReader
    {
        public ImmutableArray<SharedReferenceAddress> Read(CliTypeIdentity type) => group is [] ? []
            : [new([.. group], group.All(reference => reference.Type == group[0].Type) ? group[0].Type : null)];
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

    private sealed class NoReachingStores : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> locals) => null;
    }

    private sealed class NoRuntimeFields : IRuntimeWrittenFields
    {
        public bool IsWritten(FieldDefinitionModel field) => false;
    }

    // Items is an inline array of objects.
    private sealed class InlineArrays : IReceiverFlowInlineArrays
    {
        public FlowNodeKey? ElementField(CliTypeIdentity array, CliTypeIdentity element) =>
            array == Items && element == Object ? ItemsElement : null;
    }

    private sealed class NoTypeIdentities : ITypeIdentityResolver
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey type) => throw new InvalidOperationException("No type is resolved.");
    }

    private sealed class NoReflectionObjects : IReflectionObjectBounds
    {
        public CliTypeIdentity? Of(CilOperation operation) => null;
    }
}
