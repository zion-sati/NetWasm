// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.ImplicitThrows;
using static NetWasm.Compiler.Wasm.Tests.ImplicitThrows.ThrowBodies;

namespace NetWasm.Compiler.Wasm.Tests.ImplicitThrows;

public sealed class ImplicitThrowTailRewriterTests
{
    private readonly ImplicitThrowTailRewriter _rewriter = new();
    private readonly ImplicitThrowTailScanner _scanner = new();

    // A try_table's catch and catch_ref name an exception tag before their label; catch_all and catch_all_ref do not.
    // Each label is read past the tag, and one that names the function's block moves past the fold's blocks.
    [Fact]
    public void ATryTablesCatchLabelsAreReadPastTheirTags()
    {
        var body = Body(
            [0x02, 0x40], Get(0), Tail(2), [0x0B],
            [0x1F, 0x40, 0x04, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x02, 0x00, 0x03, 0x00],
            [0x0B]);
        var scan = _scanner.Scan(body, Throw);

        Assert.Equal([19, 22, 24, 26], scan.Labels.Select(static label => label.Start));
        Assert.All(scan.Labels, static label => Assert.True(label.NamesFunction));
        var folded = _rewriter.Rewrite(
            body, scan, new Dictionary<ManagedExceptionKind, int> { [RuntimeExceptionGetters.KindOf(2)] = 9 }, []);
        Assert.Equal(Body(
            [0x02, 0x40],
            [0x02, 0x40], Get(0), [0x0D, 0x01], [0x0B],
            [0x1F, 0x40, 0x04, 0x00, 0x00, 0x01, 0x01, 0x00, 0x01, 0x02, 0x01, 0x03, 0x01],
            [0x0B],
            [0x0F],
            [0x0B, 0x10, 0x09, 0x00]), folded.Body);
    }

    // Two kinds, thrown out of kind order: the blocks go in kind order, outermost first, and the folded calls' sites go.
    [Fact]
    public void EachKindHasItsBlockAndTheBlocksCallsHaveNoSite()
    {
        var body = Body([0x02, 0x40], [0x10, 0x00], Get(0), Tail(3), Get(0), Tail(2), [0x0B]);
        var functions = new Dictionary<ManagedExceptionKind, int>
        {
            [RuntimeExceptionGetters.KindOf(2)] = 9,
            [RuntimeExceptionGetters.KindOf(3)] = 300,
        };
        var kinds = functions.Keys.Order().ToArray();

        var folded = _rewriter.Rewrite(body, _scanner.Scan(body, Throw), functions, [5, 6, 7]);

        Assert.Equal([5, 0, 0], folded.CallSites);
        byte Label(int tag) => (byte)(2 - Array.IndexOf(kinds, RuntimeExceptionGetters.KindOf(tag)));
        byte[] Callee(int kind) => functions[kinds[kind]] == 9 ? [0x09] : [0xAC, 0x02];
        Assert.Equal(Body([0x02, 0x40, 0x02, 0x40], [0x02, 0x40], [0x10, 0x00], Get(0), [0x0D, Label(3)], Get(0),
            [0x0D, Label(2)], [0x0B], [0x0F], [0x0B, 0x10], Callee(1), [0x00], [0x0B, 0x10], Callee(0), [0x00]), folded.Body);
    }

    [Fact]
    public void RejectsAMissingArgument()
    {
        var functions = new Dictionary<ManagedExceptionKind, int>();
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite(null!, ImplicitThrowTailScan.Empty, functions, []));
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite([], null!, functions, []));
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite([], ImplicitThrowTailScan.Empty, null!, []));
    }
}
