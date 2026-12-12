// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// An abstract object the analysis follows: an object of one exact constructed type, or a delegate with its target.
internal abstract record FlowObject
{
    private FlowObject()
    {
    }

    public abstract CliTypeIdentity Type { get; }

    public sealed record Exact(CliTypeIdentity Value) : FlowObject
    {
        public override CliTypeIdentity Type => Value;

        public bool Equals(Exact? other) => other is not null && Value.Equals(other.Value);

        public override int GetHashCode() => Value.GetHashCode();
    }

    public sealed record Delegate(CliTypeIdentity DelegateType, MethodInstanceModel Target) : FlowObject
    {
        public override CliTypeIdentity Type => DelegateType;

        public bool Equals(Delegate? other) => other is not null && DelegateType.Equals(other.DelegateType) &&
            Target.CanonicalName == other.Target.CanonicalName;

        public override int GetHashCode() => HashCode.Combine(DelegateType.GetHashCode(),
            Target.CanonicalName.GetHashCode(StringComparison.Ordinal));
    }
}

internal enum FlowNodeKind
{
    // A method instance's argument by its IL number (an instance method's this is 0).
    Parameter,
    Return,
    // A runtime-async method's returned T, which its ret carries while callers see a task.
    AsyncReturn,
    Field,
    Local,
    // The value one store to a local writes, by method and the store's offset (its Slot is the local's number).
    LocalStore,
    // A value on a block's entry stack, by block and slot.
    StackEntry,
    // A call's result, by caller and IL offset.
    Result,
    // A dispatched call's or delegate invoke's receiver, by site.
    Receiver,
    // A dispatched call's or delegate invoke's argument, by site and declared parameter.
    Argument,
    // Where values go that code the analysis does not see may read: a delegate reaching it has top parameters.
    Escape,
    // A by-reference variable of a reference element type: what the locations assigned to it hold (its Read) and what
    // is stored through it (its Write), by owner, variable number and kind (ReferentVariable, in Slot).
    ReferentRead,
    ReferentWrite,
    // What the reference fields an offset address may reach hold, shared among them: by the type whose fields they are
    // (a derived type's own fields join its base's pool), with Slot 1 for its statics.
    OffsetPool,
    // The references stored into memory the program declares as data (a number, a pointer's target, a byte array's
    // elements), through a view of it as a reference (AddressCallKind.DataView): one location for the whole program, which
    // every such view reads.
    DataReferences,
}

// The by-reference variables whose locations the analysis follows across assignments and calls.
internal enum ReferentVariable
{
    // A method instance's by-reference parameter, by IL argument number.
    Parameter,
    // A method's ref local, by local number.
    Local,
    // A method's by-reference return.
    Return,
    // A dispatched call's or delegate invoke's by-reference argument, by site (or shared hub) and declared parameter.
    SiteArgument,
    // An address on a block's entry stack, by method and slot (in the owner) and block.
    StackEntry,
}

internal readonly record struct FlowNodeKey(FlowNodeKind Kind, string Owner, int Index = 0, int Slot = 0)
{
    public static FlowNodeKey Escape { get; } = new(FlowNodeKind.Escape, "");

    public static FlowNodeKey DataReferences { get; } = new(FlowNodeKind.DataReferences, "");

    public static FlowNodeKey ReferentRead(ReferentVariable variable, string owner, int index = 0) =>
        new(FlowNodeKind.ReferentRead, owner, index, (int)variable);

    public static FlowNodeKey ReferentWrite(ReferentVariable variable, string owner, int index = 0) =>
        new(FlowNodeKind.ReferentWrite, owner, index, (int)variable);
}

internal static class FlowReferents
{
    // The element type of a by-reference type whose element is a reference with no generic parameters left: the
    // by-reference variables the analysis follows. Others (by-references to value types) keep their old treatment.
    internal static CliTypeIdentity? ReferenceElement(CliTypeIdentity? type) =>
        type is { Shape: CliTypeShape.ManagedByReference, ElementType: { } element } &&
        element.StackKind == CliValueKind.ManagedReference && !type.ContainsGenericParameters
            ? element
            : null;

    // The type whose fields an object's memory holds: a struct array's element type's, a class's or struct's own.
    internal static CliTypeIdentity Exposed(CliTypeIdentity type) =>
        type is { Shape: CliTypeShape.SzArray or CliTypeShape.Array, ElementType: { IsValueType: true } element }
            ? element
            : type;
}

// Anything assignable to every type of the conjunction (no types: anything), and why the analysis stopped there.
internal sealed record FlowBound(ImmutableArray<CliTypeIdentity> Types, string Cause)
{
    // Whether every delegate the bound stands for is one the analysis saw made, with its target: a node past its object
    // cap stands for the delegates it stopped listing. An invoke of such a delegate calls each delegate of its type the
    // analysis knows, and none made where it does not see.
    public bool Followed { get; init; }

    public FlowBound And(CliTypeIdentity type) =>
        Types.Any(existing => existing.CanonicalName == type.CanonicalName) ? this : this with { Types = Types.Add(type) };

    public static FlowBound Of(CliTypeIdentity? type, string cause) =>
        new(type is null || type.ContainsGenericParameters ? [] : [type], cause);
}

internal abstract record FlowSource
{
    private FlowSource()
    {
    }

    public sealed record Object(FlowObject Value) : FlowSource;

    public sealed record Top(FlowBound Bound) : FlowSource;

    // The values of a node that pass every cast on the way.
    public sealed record Node(FlowNodeKey Key, ImmutableArray<CliTypeIdentity> Casts) : FlowSource;
}

// A source flowing into a node, with the node's declared type (its bound when its set passes the cap).
internal sealed record FlowEdge(FlowSource Source, FlowNodeKey Target, CliTypeIdentity? TargetType);

internal enum FlowSiteKind
{
    Dispatch,
    DelegateInvoke,
}

// A call whose targets depend on its receiver: the receiver and argument nodes and the result node, when the call
// returns a reference.
internal sealed record FlowSite(
    FlowSiteKind Kind,
    string Key,
    MethodInstanceModel Declaration,
    int ArgumentCount,
    FlowNodeKey? Result);

// What one method body contributes.
internal sealed record ReceiverFlowSummary(
    ImmutableArray<FlowEdge> Edges,
    ImmutableArray<FlowSite> Sites,
    // Methods it calls directly or makes a delegate to: reachable when it is.
    ImmutableArray<MethodInstanceModel> Reached,
    // Methods whose address it takes other than to make a delegate the analysis follows.
    ImmutableArray<MethodInstanceModel> AddressEscapes,
    // Unsafe.As<T>(object) calls: the type and the node holding the reinterpreted value.
    ImmutableArray<(CliTypeIdentity Type, FlowNodeKey Source)> Reinterpretations)
{
    // Value types the body reads or writes through a pointer, or whose address it turns into one: memory the program
    // may view as another type, so their fields hold what that type's do (RECEIVER_TYPE_FLOW_DESIGN.md, 11.3).
    public ImmutableArray<CliTypeIdentity> Views { get; init; } = [];

    // Addresses of reference locations that escaped, where code the analysis does not follow may offset them to a
    // neighbor: the node (a field's, or a by-reference variable's) and, for a field, the type whose fields neighbor it.
    public ImmutableArray<(FlowNodeKey Node, FlowContainer? Container)> Offsets { get; init; } = [];

    // Locations assigned to by-reference variables, with the type whose fields neighbor a field location: an offset of
    // the variable is an offset of each location.
    public ImmutableArray<(FlowNodeKey Variable, FlowNodeKey Location, FlowContainer? Container)> Locations { get; init; } = [];

    // The boxes and arrays the body makes: objects of these types exist even where no edge carries them (stored only
    // in an array's elements), so a view of the types a bound admits views them (a class's objects are its
    // constructor's receivers).
    public ImmutableArray<CliTypeIdentity> Allocated { get; init; } = [];

    // Memory the body reads or writes as another type, and the sides of its moves between types: references there
    // move as data, through the data references location (DataReferenceBridges).
    public ImmutableArray<MemoryRetyping> Retypings { get; init; } = [];

    // What the code a comparison with typeof guards adds once its group opens (TypeSwitches.TypeSwitchGroup), each with
    // its group: its calls, the methods it calls directly or makes a delegate to, and the addresses that escape there.
    public ImmutableArray<(int Group, FlowSite Site)> GuardedSites { get; init; } = [];

    public ImmutableArray<(int Group, MethodInstanceModel Method)> GuardedReached { get; init; } = [];

    public ImmutableArray<(int Group, MethodInstanceModel Method)> GuardedEscapes { get; init; } = [];
}

// The fields around a field's location: the declaring type's instance fields (and those of the types derived from it),
// or its static fields.
internal readonly record struct FlowContainer(CliTypeIdentity Type, bool Statics);
