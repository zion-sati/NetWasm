// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal enum ValueNodeKind
{
    // A method instance's argument by its IL number.
    Parameter,
    Return,
    Field,
    // A local or argument of a method with too many to follow by block: everything stored into it, and a local's zero.
    Variable,
    // What a followed local or argument holds as a block starts, by block and variable (TrackedVariable).
    BlockVariable,
    // A value on a block's entry stack, by block and slot.
    StackEntry,
    // A dispatched call's argument and result, by site (or the hub the calls of one target list share).
    Argument,
    Result,
    // The result of an instruction that gives one of several values (isinst, select, and, or), by method and offset.
    Joined,
    // 1 once a call can end: a method's, or a dispatched site's (or its hub's) by any of its targets.
    End,
    // 1 once running code has made an object of the class or of one derived from it.
    Made,
}

internal readonly record struct ValueNodeKey(ValueNodeKind Kind, string Owner, int Index = 0, int Slot = 0)
{
    public static ValueNodeKey Parameter(MethodInstanceModel method, int argument) =>
        new(ValueNodeKind.Parameter, method.CanonicalName, argument);

    public static ValueNodeKey End(MethodInstanceModel method) => End(method.CanonicalName);

    // Of a dispatched call's site or hub.
    public static ValueNodeKey End(string owner) => new(ValueNodeKind.End, owner);

    public static ValueNodeKey Made(EntityKey type) => new(ValueNodeKind.Made, $"{type}");

    public static ValueNodeKey Return(MethodInstanceModel method) => new(ValueNodeKind.Return, method.CanonicalName);
}

// Where a value comes from: a node, or no node and the values themselves. Values are those of the node, or of the literal,
// that can be here (a test on the way narrows them), before the transform. A literal the analysis does not follow is every
// value and says why (VALUE_SET_REACHABILITY_DESIGN.md, 4.2).
internal sealed record ValueSource(ValueNodeKey? Node, ValueSet Values, ValueTransform Transform, string? Cause = null)
{
    // An object that is no box of a struct that may change.
    public static ValueSource Object { get; } = Constant(ValueSet.Of(1));

    public static ValueSource StructBox { get; } = Constant(ValueSet.StructBox);

    public static ValueSource Unfollowed { get; } = Any("a value of a type the analysis does not follow");

    public static ValueSource Constant(ValueSet values) => new(null, values, ValueTransform.Identity);

    public static ValueSource Any(string cause) => new(null, ValueSet.All, ValueTransform.Identity, cause);

    public static ValueSource Of(ValueNodeKey node) => new(node, ValueSet.All, ValueTransform.Identity);

    // The source after one more step, or null where the analysis does not follow both.
    public ValueSource? Then(ValueTransform next) => Transform.Then(next) is { } joined ? this with { Transform = joined } : null;

    // Whether it can only give 0 or 1.
    public bool IsBoolean => Transform.Apply(Values).Except(ValueSet.Booleans).IsEmpty;

    // The source where the value it gives is among the accepted ones.
    public ValueSource Within(ValueSet accepted) => this with { Values = Values.Intersect(Transform.Before(accepted)) };
}

// What has to be possible first: the source giving one of the accepted values.
internal sealed record ValueGate(ValueSource Source, ValueSet Accepted)
{
    // An object of the class exists.
    public static ValueGate Made(EntityKey type) => new(ValueSource.Of(ValueNodeKey.Made(type)), ValueSet.Of(1));
}

// A source flowing into a node, once every gate is open.
internal sealed record ValueEdge(ValueSource Source, ValueNodeKey Target)
{
    public ImmutableArray<ValueGate> Gates { get; init; } = [];
}

// A block a conditional branch goes to, and the tested values that take it there.
internal sealed record ValueArm(int Successor, ValueSet Accepted);

// The conditional branch a block ends with.
internal sealed record ValueBranch(ValueSource Tested, ImmutableArray<ValueArm> Arms);

internal enum ValueCallKind
{
    // Runs the callee: its argument edges go to the callee's parameters.
    Direct,
    // Runs one of the site's targets: its argument edges go to the site's.
    Dispatch,
    // Runs the callee from somewhere else, with any arguments: its address was taken.
    Escape,
}

// A call a block makes.
internal sealed record ValueCall(ValueCallKind Kind, string Site, MethodInstanceModel Callee);

// A field a block loads or stores.
internal sealed record ValueField(ValueNodeKey Node, FieldDefinitionModel Definition, CliTypeIdentity DeclaringType);

// An instruction that may never end, by its offset: the code after it runs once the gate opens. A call ends once a target of it
// can return, a cast once a value arrives that it lets through, a load of a field once an object can have it. What it leaves on the stack when it ends is nothing or a value.
internal sealed record ValueEnding(int Offset, ValueGate Gate, bool LeavesValue)
{
    // The class whose first object opens the gate, if that is what it waits for.
    public EntityKey? Unmade { get; init; }
}

// What a part of a block adds once it can run. The part ends with an instruction that may never end, or with the block (null).
internal sealed record ValueBlockPart(
    ImmutableArray<ValueEdge> Edges,
    ImmutableArray<ValueCall> Calls,
    ImmutableArray<ValueField> Fields,
    // Class types it makes objects of, and types whose static fields it uses.
    ImmutableArray<CliTypeIdentity> Constructed,
    ImmutableArray<CliTypeIdentity> StaticTypes,
    ValueEnding? Ending);

// A block's parts in order, and the conditional branch the last ends with.
internal sealed record ValueBlock(ImmutableArray<ValueBlockPart> Parts, ValueBranch? Branch);

// What one method body contributes, by block index.
internal sealed record ValueFlowSummary(ImmutableArray<ValueBlock> Blocks);
