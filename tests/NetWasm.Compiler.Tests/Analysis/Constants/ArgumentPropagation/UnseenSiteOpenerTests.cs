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

public sealed class UnseenSiteOpenerTests
{
    [Fact]
    public void OpensTheTargetsOfAnUnlistedDeclarationAndOfASiteNoCallReads()
    {
        var declaration = Static(1);
        var other = Static(2);
        var targets = new[] { Static(3), Static(4), Static(5) };
        var places = Places([declaration, other, .. targets]);
        var read = Site(1, other, targets[0]);
        var sameDeclaration = Site(2, declaration, targets[1]);
        var unread = Site(3, other, targets[2]);
        var sites = Sites(read, sameDeclaration, unread);
        var declarations = new[] { read, sameDeclaration, unread }
            .ToLookup(static site => site.Declaration.CanonicalName, StringComparer.Ordinal);
        bool[] boundary = [false, true, false, false, false];
        var opener = new UnseenSiteOpener();

        var open = opener.Open(boundary,
        [
            [
                Call(other) with { DispatchSite = read.Key },
                Call(declaration) with { DispatchSite = sameDeclaration.Key },
                // A site that is not listed may reach any target its declaration has anywhere.
                Call(declaration) with { DispatchSite = "Caller@000000ff" },
                Call(other),
            ],
        ], sites, declarations, places);

        Assert.Equal([false, true, false, true, true], open);
        Assert.Equal([false, true, false, false, false], boundary);
    }
}
