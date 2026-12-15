// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// One of the program's assemblies whose own attributes answer a query on an assembly known only at run time: Pushes is
// how the dispatch gets that assembly's one Assembly object to compare the target with (typeof(T).Assembly,
// Assembly.GetEntryAssembly(), or RuntimeAssembly.Find by its name).
internal sealed record RuntimeAssemblyAttributeCase(
    AssemblyIdentity Assembly,
    ImmutableArray<(CilOperation Operation, CilOperand Operand)> Pushes,
    AttributeQueryEntry Selection) : RuntimeAttributeCase(Selection)
{
    internal override ImmutableArray<(CilOperation Operation, CilOperand Operand)> Comparand => Pushes;
}

// What becomes of an attribute query whose target is an assembly known only at run time: answered by a switch over the
// program's assemblies that carry the attribute (RuntimeTypeAttributeQueryReducer), or kept at its run-time path, which
// throws PlatformNotSupportedException, and why (UnplannedAttributeQueryFinder reports it).
internal abstract record RuntimeAssemblyAttributeQueryDecision
{
    private RuntimeAssemblyAttributeQueryDecision()
    {
    }

    // The target is not an assembly known only at run time: the query is not this lowering's.
    internal sealed record NotRunTimeAssembly : RuntimeAssemblyAttributeQueryDecision;

    internal sealed record Answered(ResolvedAttributeQuery Query, ImmutableArray<RuntimeAssemblyAttributeCase> Cases)
        : RuntimeAssemblyAttributeQueryDecision;

    // The filter is not one sealed attribute type the compile knows.
    internal sealed record Unresolved : RuntimeAssemblyAttributeQueryDecision;

    // The filter is one sealed attribute type, but the query cannot be answered from the program's assemblies: the
    // program creates its own Assembly class, which answers the query itself, or an attribute cannot be built here.
    internal sealed record Declined(string Reason) : RuntimeAssemblyAttributeQueryDecision;
}
