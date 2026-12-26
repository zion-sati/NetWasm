// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

// States, and what they hold.
internal static class FreshObjectFixtures
{
    internal static readonly FreshValue Zero = Number(0);
    internal static readonly FreshValue Null = new FreshValue.Constant(CilOperation.LoadNull, new CilOperand.None());
    internal static readonly CliTypeIdentity Reference = Pair;
    internal static readonly FieldInstanceModel Link = Field(3, "Link", Reference);
    internal static readonly EntityKey LinkKey = Link.Definition.Key;

    internal static FreshValue Number(int value) => new FreshValue.Constant(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static FreshValue Local(int index) => new FreshValue.Copy((false, index));

    internal static FreshValue Argument(int index) => new FreshValue.Copy((true, index));

    internal static FreshValue Object(int site) => new FreshValue.Object(site);

    internal static FreshObjectState State(params FreshValue?[] stack) =>
        FreshObjectState.Empty with { Stack = stack.Aggregate(FreshStack.Empty, static (known, value) => known.Push(value)) };

    internal static FreshObjectMethod Method(params Slot[] exposed) => new(Body(new CilBuilder().Return()), new HashSet<Slot>(exposed));

    extension(FreshObjectState state)
    {
        internal FreshObjectState With(int site, params (EntityKey Field, FreshValue? Value)[] fields) => state with
        {
            Objects = state.Objects.SetItem(site, fields.ToImmutableDictionary(static field => field.Field, static field => field.Value)),
        };

        internal FreshObjectState In(int site, params Slot[] slots) => state with
        {
            Slots = state.Slots.SetItems(slots.Select(slot => new KeyValuePair<Slot, int>(slot, site))),
        };

        // The slots hold the object on some of the paths.
        internal FreshObjectState MaybeIn(int site, params Slot[] slots) => state with
        {
            PossibleSlots = state.PossibleSlots.Union(slots.Select(slot => (slot, site))),
        };

        // Everything the state holds, in one order.
        internal string Text() => string.Join(" ",
            state.Stack.Values.Reverse().Select(Text)
                .Concat(state.Slots.OrderBy(static slot => slot.Key).Select(static slot => $"{Name(slot.Key)}=o{slot.Value}"))
                .Concat(state.PossibleSlots.Order().Select(static slot => $"{Name(slot.Slot)}?o{slot.Site}"))
                .Concat(state.Objects.OrderBy(static known => known.Key).Select(static known => $"o{known.Key}{{" + string.Join(",",
                    known.Value.OrderBy(static field => field.Key.MetadataToken)
                        .Select(static field => $"{field.Key.MetadataToken & 0xFF}:{Text(field.Value)}")) + "}")));
    }

    internal static string Text(FreshValue? value) => value switch
    {
        FreshValue.Constant { Operand: CilOperand.ConstantI4 { Value: var number } } => $"{number}",
        FreshValue.Constant { Operand: CilOperand.ConstantI8 { Value: var number } } => $"{number}L",
        FreshValue.Constant => "null",
        FreshValue.Copy { Slot: var slot } => Name(slot),
        FreshValue.Object { Site: var site } => $"o{site}",
        _ => "?",
    };

    private static string Name(Slot slot) => (slot.IsArgument ? "a" : "l") + slot.Index;
}

// The slots, by number, that can stand for a field.
internal sealed class ReferenceSlots(params int[] accepted) : IReferenceSlotClassifier
{
    public bool Classify(CilMethodBody body, Slot slot, CliTypeIdentity field) => accepted.Contains(slot.Index);
}

// Keeps every value but the ones refused.
internal sealed class FakeFieldValues(params FreshValue[] refused) : IFreshFieldValueReader
{
    public FreshValue? Read(CilMethodBody body, CliTypeIdentity type, FreshValue? value) => value is null || refused.Contains(value) ? null : value;
}

// Only the given class has a finalizer.
internal sealed class FakeFinalizers(CliTypeIdentity? finalizable = null) : IFinalizerResolver
{
    public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType) =>
        allocatedType == finalizable ? ObjectReplacementFixtures.Method(9, "Finalize", false, allocatedType) : null;
}

internal sealed class FakeFieldDefaults : IFreshFieldDefaultReader
{
    public FreshValue? Read(CliTypeIdentity type) => type.StackKind == CliValueKind.ManagedReference ? Null : Zero;
}
