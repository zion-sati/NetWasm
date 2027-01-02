// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// A new object of a class, a literal, or the box of a value. A nullable value boxes to null or to its underlying type, and
// the box of a reference is the reference. A new array is left to its static type, which says all a test may use of it.
internal sealed class CreatedTypeReader(
    ICalledMethodResolver calledMethods,
    INullableTypeResolver nullableTypes) : ICreatedTypeReader
{
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        switch (instruction)
        {
            case { Operation: CilOperation.LoadString }:
                return String;
            case { Operation: CilOperation.NewObject }:
                return _calledMethods.Resolve(instruction) is { } constructor && Closed(body, constructor.DeclaringType) is
                { IsValueType: false, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } created
                    ? created
                    : null;
            case { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var boxed } }:
                return Closed(body, boxed) is { IsValueType: true } value
                    ? _nullableTypes.Resolve(value) ?? value
                    : null;
            default:
                return null;
        }
    }

    private static CliTypeIdentity? Closed(CilMethodBody body, CliTypeIdentity type)
    {
        var closed = type.Substitute(
            body.MethodInstance?.DeclaringType.TypeArguments ?? ImmutableArray<CliTypeIdentity>.Empty,
            body.MethodInstance?.MethodArguments ?? ImmutableArray<CliTypeIdentity>.Empty);
        return closed.ContainsGenericParameters ? null : closed;
    }
}
