// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// What an instruction may change of the field reads a method keeps or moves: a slot's field read (`ldloc s; ldfld f`)
// and a static field read. FieldLoadReuser drops what an effect changes from the reads it holds; the loop hoister
// moves a read out of a loop only where nothing in the loop has an effect on it; the repeated array access planner
// forgets what a block checked through a stored slot, and the rows x[i] it checked where an instruction may change the
// reference an array element holds.
internal abstract record FieldLoadEffect
{
    private FieldLoadEffect()
    {
    }

    // For a store of a whole value of a value type, the first kind of field it may change through a managed pointer
    // into the memory it writes (FieldContainer): every slot's read of a field of that kind or a later one. Null
    // otherwise.
    public FieldContainer? Overwrites { get; init; }

    // Whether the instruction may change the reference an array element holds, as the row x[i] of a jagged array: a
    // store of a reference, or of a value whose type may be one, to an array element; a static access that may run its
    // type's initializer; and everything that may run code or write through an address.
    public bool ChangesReferenceElements =>
        this is Everything or StaticAccess { RunsInitializer: true } or ElementStore { MayStoreReference: true };

    // Changes none of them.
    internal sealed record None : FieldLoadEffect
    {
        internal static readonly None Instance = new();
    }

    // May change any field and run any code: a call other than a pure Math one or a loop version's mark, an indirect
    // call, a store through an address, a block copy or fill, an exchange, a static access whose field cannot be
    // described.
    internal sealed record Everything : FieldLoadEffect
    {
        internal static readonly Everything Instance = new();
    }

    // A store to the field of whatever object: every slot's read of that field may change.
    internal sealed record FieldStore(EntityKey Definition) : FieldLoadEffect;

    // A store to the slot, whose fields are then another object's.
    internal sealed record SlotStore(Slot Slot) : FieldLoadEffect;

    // A store to an array element, which no field read names.
    internal sealed record ElementStore : FieldLoadEffect
    {
        // The stored value may be a reference: stelem.ref, or an element type that is not a value type.
        public bool MayStoreReference { get; init; }
    }

    // An access to a static of the declaring type. Where it may run the type's initializer, that runs first unless an
    // earlier access ran it, and may run any code; where the emitted code checks no initializer there
    // (IStaticAccessInitializerClassifier), it runs nothing. A store also changes the static of every instantiation of
    // its definition.
    internal sealed record StaticAccess(string DeclaringType, EntityKey? Stored, bool RunsInitializer) : FieldLoadEffect;
}

// The effects of one method body's instructions, by index.
internal interface IFieldLoadEffects
{
    FieldLoadEffect Of(int index);
}

// Makes the effects of a method body's instructions.
internal interface IFieldLoadEffectsFactory
{
    IFieldLoadEffects Create(CilMethodBody body);
}

internal sealed class FieldLoadEffectsFactory(
    ICalledMethodResolver calledMethods,
    IPureMathCallClassifier pureCalls,
    IVersionMarkReader marks,
    IFieldRepository fields,
    IOverwrittenContainerFinder overwritten,
    IStaticAccessInitializerClassifier staticInitializers,
    ISlotDeclaredTypeReader slots,
    IAddressTakenVariableFinder addressTaken)
    : IFieldLoadEffectsFactory
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly IVersionMarkReader _marks = marks ?? throw new ArgumentNullException(nameof(marks));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IOverwrittenContainerFinder _overwritten = overwritten ?? throw new ArgumentNullException(nameof(overwritten));
    private readonly IStaticAccessInitializerClassifier _staticInitializers =
        staticInitializers ?? throw new ArgumentNullException(nameof(staticInitializers));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public IFieldLoadEffects Create(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new FieldLoadEffects(_calledMethods, _pureCalls, _marks, _fields, _overwritten, _staticInitializers, _slots, body,
            _addressTaken.Find(body.Instructions));
    }
}

// A loop version's marks (InBoundsIndex, NonZeroAddress) return their first argument and change nothing.
internal sealed class FieldLoadEffects(
    ICalledMethodResolver calledMethods, IPureMathCallClassifier pureCalls, IVersionMarkReader marks, IFieldRepository fields,
    IOverwrittenContainerFinder overwritten, IStaticAccessInitializerClassifier staticInitializers, ISlotDeclaredTypeReader slots,
    CilMethodBody body, HashSet<Slot> exposed) : IFieldLoadEffects
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly IVersionMarkReader _marks = marks ?? throw new ArgumentNullException(nameof(marks));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IOverwrittenContainerFinder _overwritten = overwritten ?? throw new ArgumentNullException(nameof(overwritten));
    private readonly IStaticAccessInitializerClassifier _staticInitializers =
        staticInitializers ?? throw new ArgumentNullException(nameof(staticInitializers));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly CilMethodBody _body = body ?? throw new ArgumentNullException(nameof(body));
    private readonly HashSet<Slot> _exposed = exposed ?? throw new ArgumentNullException(nameof(exposed));

    public FieldLoadEffect Of(int index)
    {
        var body = _body;
        var exposed = _exposed;
        var instruction = body.Instructions[index];
        switch (instruction.Operation)
        {
            case CilOperation.StoreField:
                // A volatile field's store, or one into an explicit layout, is as a store of a type not known.
                return new FieldLoadEffect.FieldStore(CilOperands.FieldKey(instruction.Operand))
                {
                    Overwrites = _overwritten.Find(FieldOperand.Describe(instruction.Operand, _fields)?.Type),
                };
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                Slot slot = (instruction.Operation == CilOperation.StoreArgument, ((CilOperand.Index)instruction.Operand).Value);
                // A managed pointer may point into a slot whose address the method takes.
                return new FieldLoadEffect.SlotStore(slot)
                {
                    Overwrites = exposed.Contains(slot) ? _overwritten.Find(_slots.Read(body, slot)) : null,
                };
            case CilOperation.StoreArrayElement or CilOperation.StoreRectangularArrayElement:
                // The decoder gives stelem its element type and a rectangular store its array type.
                var type = ((CilOperand.TypeIdentity)instruction.Operand).Value;
                var element = instruction.Operation == CilOperation.StoreArrayElement ? type : type.ElementType!;
                return new FieldLoadEffect.ElementStore
                {
                    Overwrites = _overwritten.Find(element),
                    MayStoreReference = !element.IsValueType,
                };
            case CilOperation.StoreArrayElementReference:
                return new FieldLoadEffect.ElementStore { MayStoreReference = true };
            case CilOperation.LoadStaticField or CilOperation.StoreStaticField or CilOperation.LoadStaticFieldAddress:
                return FieldOperand.Describe(instruction.Operand, _fields) is { } statics
                    ? new FieldLoadEffect.StaticAccess(statics.DeclaringType,
                        instruction.Operation == CilOperation.StoreStaticField ? CilOperands.FieldKey(instruction.Operand) : null,
                        _staticInitializers.MayRunInitializer(statics.DeclaringDefinition))
                    {
                        Overwrites = instruction.Operation == CilOperation.StoreStaticField
                            ? _overwritten.Find(statics.Type)
                            : null,
                    }
                    : FieldLoadEffect.Everything.Instance;
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject:
                return instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } target &&
                    (_pureCalls.IsPure(target) || _marks.Read(instruction) > 0)
                        ? FieldLoadEffect.None.Instance
                        : FieldLoadEffect.Everything.Instance;
            case CilOperation.CallIndirect or CilOperation.StoreObject or CilOperation.CopyObject or CilOperation.CopyBlock or
                CilOperation.InitializeBlock or CilOperation.InitializeObject or CilOperation.CompareExchange:
                return FieldLoadEffect.Everything.Instance;
            default:
                return FieldLoadEffect.None.Instance;
        }
    }
}
