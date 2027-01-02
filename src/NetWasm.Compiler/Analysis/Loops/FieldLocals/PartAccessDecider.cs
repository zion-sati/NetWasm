// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// An address can be read as another type than its own, whose bytes and fields are then others. An access stays within the
// part where it names a field of the part's own type, takes a value of that type or one stored the same way, or passes the
// address as the address of that type. An object is passed as a reference, whatever class or interface the callee names:
// what the callee does with it says which fields it reaches.
internal sealed class PartAccessDecider(
    IAccessedFieldReader fields,
    ITypeDefinitionResolver types,
    ICalledMethodResolver calledMethods,
    IArgumentTypeReader argumentTypes) : IPartAccessDecider
{
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public bool StaysWithin(CilInstruction instruction, int operand, CliTypeIdentity part)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(part);
        return instruction.Operation switch
        {
            CilOperation.LoadField or CilOperation.StoreField or CilOperation.LoadFieldAddress => Declares(part.Unmodified(), instruction),
            CilOperation.StoreObject when PrimitiveStorageWidths.StoredBytesOf(part.Unmodified()) is { } bytes =>
                bytes == PrimitiveStorageWidths.StoredBytesOf(CilOperands.Type(instruction.Operand).Unmodified()),
            CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.CopyObject or CilOperation.InitializeObject =>
                AreStoredAlike(CilOperands.Type(instruction.Operand), part),
            CilOperation.Call or CilOperation.CallVirtual => _calledMethods.Resolve(instruction) is { } callee &&
                _argumentTypes.Read(callee, operand)?.Unmodified() is { } argument && (argument.StackKind == CliValueKind.ManagedReference
                    ? part.StackKind == CliValueKind.ManagedReference
                    : argument is { StackKind: CliValueKind.ManagedAddress, ElementType: { } addressed } && AreStoredAlike(addressed, part)),
            _ => true,
        };
    }

    // A field named by definition belongs to a type that is not generic.
    private bool Declares(CliTypeIdentity part, CilInstruction instruction) => instruction.Operand is CilOperand.FieldInstance { Value: var field }
        ? field.DeclaringType.Unmodified().Equals(part)
        : part.Shape == CliTypeShape.Named && _types.ResolveTypeIdentity(part).Key == _fields.Read(instruction).Owner;

    private static bool AreStoredAlike(CliTypeIdentity one, CliTypeIdentity other)
    {
        var (left, right) = (one.Unmodified(), other.Unmodified());
        return left.Equals(right) ||
            left.StackKind == CliValueKind.ManagedReference && right.StackKind == CliValueKind.ManagedReference ||
            PrimitiveStorageWidths.Of(left) is { } width && width == PrimitiveStorageWidths.Of(right);
    }
}
