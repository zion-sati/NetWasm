// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// What the exception contract tests share: a one-block method (the block starts at offset 0), groups and clauses over it.
internal static class StructuredExceptionFixtures
{
    public static StructuredMethod Method() => StructuredContractFixtures.Method();

    public static StructuredBlockDefinition Block(StructuredMethod method) => Assert.Single(method.Blocks.Values);

    // A group of try range [0, 1) over the method's block, parented to the given group.
    public static StructuredExceptionGroup Group(StructuredMethod method, int id = 0, StructuredExceptionGroupId? parent = null) =>
        new(new(id), parent, 0, 1, [new StructuredExceptionCode(StructuredSequence.Empty)], [], [], null, null)
        {
            ProtectedBlocks = [Block(method).Id],
        };

    public static StructuredMethod With(StructuredMethod method, params StructuredExceptionGroup[] groups) => method with
    {
        ExceptionGroups = groups.ToImmutableDictionary(group => group.Id),
    };

    // A catch clause whose handler is the method's block.
    public static StructuredExceptionClause Catch(StructuredMethod method) =>
        new(CilExceptionRegionKind.Catch, 0, 1, new EntityKey(new AssemblyIdentity("Fixture"), 0x02000001), null,
            StructuredSequence.Empty, null)
        {
            HandlerBlock = Block(method).Id,
        };

    public static StructuredExceptionClause Finally(StructuredMethod method) =>
        new(CilExceptionRegionKind.Finally, 0, 1, null, null, StructuredSequence.Empty, null)
        {
            HandlerBlock = Block(method).Id,
        };

    // A filter clause whose filter and handler are the method's block.
    public static StructuredExceptionClause Filter(StructuredMethod method) =>
        new(CilExceptionRegionKind.Filter, 0, 1, null, 0, StructuredSequence.Empty, StructuredSequence.Empty)
        {
            HandlerBlock = Block(method).Id,
            FilterBlock = Block(method).Id,
        };

    // A sequence holding one exception region of each group, in order, so that the sequences differ.
    public static StructuredSequence Regions(params int[] groups) =>
        new([.. groups.Select(group => (StructuredRegion)new StructuredExceptionRegion(new(group), null))]);
}
