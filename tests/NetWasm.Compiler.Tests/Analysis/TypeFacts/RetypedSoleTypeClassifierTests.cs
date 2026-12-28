// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class RetypedSoleTypeClassifierTests
{
    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, false, false)]
    public void AnUnextendedClassInDoubtIsExactOnlyWhereItIsSealed(bool unextended, bool isSealed, bool doubted, bool exact) =>
        Assert.Equal(exact, new RetypedSoleTypeClassifier(new Sole(unextended), new Sole(isSealed), doubted ? new RetypedReferences(Text) : new RetypedReferences())
            .IsSole(Text));

    [Fact]
    public void EveryPartIsRequired()
    {
        var sole = new Sole(true);

        Assert.Throws<ArgumentNullException>("unextendedClasses", () => new RetypedSoleTypeClassifier(null!, sole, new RetypedReferences()));
        Assert.Throws<ArgumentNullException>("sealedTypes", () => new RetypedSoleTypeClassifier(sole, null!, new RetypedReferences()));
        Assert.Throws<ArgumentNullException>("retypedReferences", () => new RetypedSoleTypeClassifier(sole, sole, null!));
    }

    private sealed class Sole(bool answer) : ISoleRuntimeTypeClassifier
    {
        public bool IsSole(CliTypeIdentity type) => answer;
    }
}
