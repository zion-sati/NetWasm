// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ExceptionGroupEntryFinderTests
{
    private static readonly StructuredExceptionGroupDraft s_group = new(11, 1, [], [], []);

    [Fact]
    public void AProtectedBlockStartsAtItsEntryAlone()
    {
        var state = State(dispatchesScopes: false);

        Assert.Same(s_group, new ExceptionGroupEntryFinder().Find(state, 11));
        Assert.Null(new ExceptionGroupEntryFinder().Find(state, 12));
    }

    [Fact]
    public void AScopeLaidOutAsADispatcherEntersItBeforeItsProtectedBlocks()
    {
        var state = State(dispatchesScopes: true);

        Assert.Null(new ExceptionGroupEntryFinder().Find(state, 11));

        state.ActiveDispatchers.Push(ImmutableHashSet.Create(11, 12));
        Assert.Same(s_group, new ExceptionGroupEntryFinder().Find(state, 11));
    }

    [Fact]
    public void ItRequiresAState() =>
        Assert.Throws<ArgumentNullException>(() => new ExceptionGroupEntryFinder().Find(null!, 11));

    private static ControlFlowStructuringState State(bool dispatchesScopes) =>
        new(ControlFlowStructuringStateTestFactory.Create().Validated!)
        {
            DispatchesScopes = dispatchesScopes,
            ExceptionGroupsByEntry = new() { [11] = s_group },
        };
}
