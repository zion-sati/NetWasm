// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// An address, or a ref struct, stored anywhere but in a part of the method's own variables made to hold one: in what a
// caller's reference, a pointer or an address a call found leads to, or as a number. The result of a call given no address is
// another one than the method was given.
internal sealed class StoredAddressDetector(
    IAddressCarrierClassifier carriers,
    IAccessedFieldReader fields,
    ICalledMethodResolver calledMethods,
    IGivenArgumentTypeReader given,
    IOwnVariablePartReader variables,
    IPartAccessDecider parts) : IAddressEscapeDetector
{
    private readonly IAddressCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IGivenArgumentTypeReader _given = given ?? throw new ArgumentNullException(nameof(given));
    private readonly IOwnVariablePartReader _variables = variables ?? throw new ArgumentNullException(nameof(variables));
    private readonly IPartAccessDecider _parts = parts ?? throw new ArgumentNullException(nameof(parts));

    public bool Detect(AddressedCode code, int index)
    {
        ArgumentNullException.ThrowIfNull(code);
        var instruction = code.Block[index];
        var stored = instruction.Operation switch
        {
            CilOperation.StoreField => _fields.Read(instruction).Type,
            CilOperation.StoreObject or CilOperation.CopyObject => CilOperands.Type(instruction.Operand),
            _ => null,
        };
        if (stored is null) return false;
        var carried = _carriers.Carries(stored);
        // A block copy's source is an address too, of the value it stores.
        var isNumber = !carried && instruction.Operation != CilOperation.CopyObject &&
            code.Stacks[instruction.Offset][^1] == CliValueKind.ManagedAddress;
        return isNumber || carried && !StaysOwn(code, index) && !IsGivenNoAddress(code, index);
    }

    // Whether the store is into a part of one of the method's own variables, as the type that part has.
    private bool StaysOwn(AddressedCode code, int index)
    {
        var instruction = code.Block[index];
        return _variables.Read(code, index, code.Stacks[instruction.Offset].Length - 2) is { } part && _parts.StaysWithin(instruction, 0, part);
    }

    // Whether the value stored is the result of the call just before, which was given no address, ref struct or native int.
    // What was on the stack before a call that returns nothing is no result.
    private bool IsGivenNoAddress(AddressedCode code, int index) => index > 0 &&
        code.Block[index - 1] is { Operation: CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject } call &&
        code.Block[index].Operation != CilOperation.CopyObject &&
        _calledMethods.Resolve(call) is { } called &&
        (call.Operation == CilOperation.NewObject || called.Signature.ReturnSignatureType.StackKind != CliValueKind.Void) &&
        _given.Read(new(called, call.Operation == CilOperation.NewObject))
            .All(type => type.StackKind != CliValueKind.NativeInt && !_carriers.Carries(type));
}
