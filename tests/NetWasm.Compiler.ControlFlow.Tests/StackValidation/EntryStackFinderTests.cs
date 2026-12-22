// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The blocks control enters other than by an edge. Each block here is one instruction.
public sealed class EntryStackFinderTests
{
    [Fact]
    public void AMethodStartsEmptyAndAHandlerOrFilterWithWhatWasThrown()
    {
        var entries = Find([Region(CilExceptionRegionKind.Catch, 2), Region(CilExceptionRegionKind.Finally, 3), Region(CilExceptionRegionKind.Fault, 4),
            Region(CilExceptionRegionKind.Filter, 6, filter: 5)]);

        Assert.Equal(["0: ", "2: ManagedReference", "3: ", "4: ", "6: ManagedReference", "5: ManagedReference"], entries);
    }

    [Fact]
    public void AHandlerOfTwoRegionsIsOneEntryAndAnUnreachableOneIsNone() =>
        Assert.Equal(["0: ", "2: ManagedReference"],
            Find([Region(CilExceptionRegionKind.Catch, 2), Region(CilExceptionRegionKind.Catch, 2), Region(CilExceptionRegionKind.Catch, 7)]));

    [Fact]
    public void AHandlerCannotStartWithTwoStacks()
    {
        var failure = Assert.Throws<CompilerException>(() => Find([Region(CilExceptionRegionKind.Catch, 2), Region(CilExceptionRegionKind.Finally, 2)]));

        Assert.Equal((DiagnosticCode.InvalidCil, "incompatible exception entry stack at IL_0002", "Run", 2),
            (failure.Diagnostic.Code, failure.Diagnostic.Message, failure.Diagnostic.Method, failure.Diagnostic.IlOffset));
    }

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, int handler, int? filter = null) => new(kind, 0, 1, handler, 1, null, filter);

    // Eight blocks, of which the last is unreachable.
    private static string[] Find(ImmutableArray<CilExceptionRegion> regions)
    {
        CilInstruction[] instructions = [.. Enumerable.Range(0, 8).Select(offset => I(offset, CilOperation.Return))];
        ImmutableArray<BasicBlock> blocks = [.. instructions.Select(instruction => new BasicBlock(instruction.Offset, instruction.Offset, [instruction]))];
        var edges = blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<int>.Empty);
        var body = Body(CliValueKind.Void, 8, [], instructions) with { ExceptionRegions = regions };

        return [.. new EntryStackFinder().Find(new(body, blocks, edges, edges, edges, edges, [.. Enumerable.Range(0, 7)]))
            .Select(entry => $"{entry.Block}: {string.Join(" ", entry.Stack)}")];
    }
}
