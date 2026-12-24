// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class InlinedMethodOpenerTests
{
    [Fact]
    public void OpensTheInlinedMethodsThatHaveAPlace()
    {
        var inlined = Static(2);
        var places = Places(Static(1), inlined);
        var body = Echo(3);
        body = Built(body.Method, body.Body with { InlinedMethods = [inlined.CanonicalName, "another"] });
        var open = new bool[2];

        var opener = new InlinedMethodOpener();
        opener.Open(open, places, body);

        Assert.Equal([false, true], open);
    }
}
