// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// An address put in a ref struct comes out as a number when the ref struct's memory is read as one. So the address of a ref
// struct, or of a reference, must be taken as the type it is the address of wherever it goes. Those of the method's
// variables, and those its arguments and reference locals hold, are followed; one that is stored, returned, moved or left by
// only some of the paths that join is not. One a call returns or that is read from memory is not followed at all.
internal sealed class RetypedCarrierFinder(
    IAddressCarrierClassifier carriers,
    IArgumentTypeReader argumentTypes,
    IStructFieldUseReader uses,
    IAccessedFieldReader fields,
    ICalledMethodResolver calledMethods) : IRetypedCarrierFinder
{
    private readonly IAddressCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));
    private readonly IStructFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public bool Finds(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        var arguments = Enumerable.Range(0, method.FirstParameterArgument + method.Signature.ParameterSignatureTypes.Length)
            .Select(argument => _argumentTypes.Read(method, argument)!).ToArray();
        return body.Instructions.Any(GivesCarrierAddress) ||
            Retypes(body, CilOperation.LoadLocalAddress, body.LocalSignatureTypes, static type => type) ||
            Retypes(body, CilOperation.LoadLocal, body.LocalSignatureTypes, Addressed) ||
            Retypes(body, CilOperation.LoadArgumentAddress, arguments, static type => type) ||
            Retypes(body, CilOperation.LoadArgument, arguments, Addressed);
    }

    // Whether an address the instruction loads, one of what `addressed` reads from the variable's type, is taken as another type.
    private bool Retypes(
        CilMethodBody body, CilOperation address, IReadOnlyList<CliTypeIdentity> variables, Func<CliTypeIdentity, CliTypeIdentity?> addressed)
    {
        var followed = Enumerable.Range(0, variables.Count)
            .Select(variable => (Variable: variable, Type: addressed(variables[variable])))
            .Where(followed => followed.Type is { } type && _carriers.Carries(type))
            .ToDictionary(static followed => followed.Variable, static followed => followed.Type!);
        return followed.Count > 0 && _uses.Read(body, address, followed).Any(static use => use.Kind == StructFieldUseKind.Kept);
    }

    // Whether the instruction gives the address of a ref struct, or of a reference, from a call or from memory.
    private bool GivesCarrierAddress(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Call or CilOperation.CallVirtual =>
            _calledMethods.Resolve(instruction) is not { } called || AddressesCarrier(called.Signature.ReturnSignatureType),
        CilOperation.LoadField => AddressesCarrier(_fields.Read(instruction).Type),
        CilOperation.LoadObject => AddressesCarrier(CilOperands.Type(instruction.Operand)),
        _ => false,
    };

    private bool AddressesCarrier(CliTypeIdentity type) => Addressed(type) is { } target && _carriers.Carries(target);

    private static CliTypeIdentity? Addressed(CliTypeIdentity type) =>
        type.Unmodified() is { StackKind: CliValueKind.ManagedAddress, ElementType: { } target } ? target : null;
}
