// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncBodyRewriterTests
{
    private readonly Rewrites _rewrites = new();

    // Each element is rewritten at the source offset of the mark before it.
    [Fact]
    public void RewritesEachElementAtItsSourceOffset()
    {
        CilBodyLabel first = new(), second = new();
        CilBodyElement[] elements =
        [
            CilBodyElements.Op(CilOperation.Duplicate), CilBodyElements.Mark(first), CilBodyElements.Op(CilOperation.Nop),
            CilBodyElements.Mark(second), CilBodyElements.Op(CilOperation.Pop),
        ];
        var request = Request() with
        {
            Reading = new(new([], [.. elements], []), ImmutableDictionary<int, CilBodyLabel>.Empty.Add(0, first).Add(5, second)),
        };

        var rewritten = new RuntimeAsyncBodyRewriter(_rewrites, _rewrites).Rewrite(request);

        Assert.Equal(["Duplicate", "Call Mark", "Nop", "Call Mark", "Pop"], Text(rewritten));
        Assert.Equal([0, 5], _rewrites.Marks);
        Assert.Equal([-1, 0, 5], _rewrites.Instructions);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyRewriter(null!, _rewrites));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyRewriter(_rewrites, null!));
    }

    private sealed class Rewrites : IRuntimeAsyncMarkRewriter, IRuntimeAsyncInstructionRewriter
    {
        public List<int> Marks { get; } = [];

        public List<int> Instructions { get; } = [];

        public ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request, CilBodyElement.Mark mark, int offset)
        {
            Marks.Add(offset);
            return [CilBodyElements.Call(Method("Mark"))];
        }

        public ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request, CilBodyElement element, int offset)
        {
            Instructions.Add(offset);
            return [element];
        }
    }
}
