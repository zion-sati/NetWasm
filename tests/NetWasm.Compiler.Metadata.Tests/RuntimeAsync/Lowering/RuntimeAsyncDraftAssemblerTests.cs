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

public sealed class RuntimeAsyncDraftAssemblerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaresTheLocalsAndRegionsOfTheLoweredBody(bool all)
    {
        CilBodyLocal declared = new(Integer), site = new(Reference);
        var frame = all ? new CilBodyLocal(Class("Frame")) : null;
        var locals = Locals(hasResult: all);
        CilBodyRegion first = Region(), second = Region(), guarding = Region();
        var moved = new CilBodyLabel();
        var source = new CilBodyDraft([declared], [], [first, second]) { InitializesLocals = false };
        var guard = new RuntimeAsyncGuard([], [], [], all ? guarding : null, all);
        var body = new RuntimeAsyncComposedBody([CilBodyElements.Op(CilOperation.Nop)], guard, frame);

        var draft = new RuntimeAsyncDraftAssembler().Assemble(source, locals, [site], body,
            new Dictionary<int, CilBodyLabel> { [1] = moved });

        CilBodyLocal[] framed = all ? [frame!] : [];
        CilBodyLocal[] tail = all ? [locals.Result!, locals.Direct] : [];
        Assert.Equal(
        [
            declared, locals.Mode, locals.Execution, locals.Token, locals.Synchronization, locals.Returned, .. framed,
            locals.State, locals.Suspending, locals.Exception, locals.Faulted, .. tail, site,
        ], draft.Locals);
        Assert.Equal(["Nop"], Text(draft.Elements));
        CilBodyRegion[] guarded = all ? [guarding] : [];
        Assert.Equal([first, second with { TryStart = moved }, .. guarded], draft.Regions);
        Assert.False(draft.InitializesLocals);
    }

    private static CilBodyRegion Region() => new(CilExceptionRegionKind.Finally, new(), new(), new(), new());
}
