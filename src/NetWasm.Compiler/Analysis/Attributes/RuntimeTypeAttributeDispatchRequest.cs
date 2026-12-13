// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// One object a query's target known only at run time can be, and the selection planned for it. Comparand pushes that
// object, which the dispatch compares with the target by reference: it neither allocates nor throws.
internal abstract record RuntimeAttributeCase(AttributeQueryEntry Selection)
{
    internal abstract ImmutableArray<(CilOperation Operation, CilOperand Operand)> Comparand { get; }
}

// One run-time type whose attributes answer the query, and the selection planned for it: the comparand is its static Type
// object (typeof).
internal sealed record RuntimeTypeAttributeCase(CliTypeIdentity Type, AttributeQueryEntry Selection) :
    RuntimeAttributeCase(Selection)
{
    internal override ImmutableArray<(CilOperation Operation, CilOperand Operand)> Comparand =>
        [(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Type)),
         (CilOperation.MaterializeType, new CilOperand.TypeIdentity(Type))];
}

// A query whose target is known only at run time (a Type or an assembly): each case is an object of the program's that
// the target may be and that carries the filter attribute, and Otherwise answers for every other one. A null target
// throws NullReferenceException for an instance call, or ArgumentNullException naming NullArgumentName for Attribute's
// statics and the extensions.
internal sealed record RuntimeTypeAttributeDispatchRequest(
    AttributeQueryCall Call,
    ImmutableArray<CliTypeIdentity> ArgumentTypes,
    ImmutableArray<RuntimeAttributeCase> Cases,
    AttributeQueryEntry Otherwise,
    bool? InheritConstant,
    CliTypeIdentity ResultArrayType,
    MethodInstanceModel? AmbiguityConstructor,
    MethodInstanceModel NullTargetException,
    string? NullArgumentName,
    int FirstLocal);
