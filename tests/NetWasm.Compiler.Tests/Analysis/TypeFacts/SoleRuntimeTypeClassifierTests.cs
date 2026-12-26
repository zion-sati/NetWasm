// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class SoleRuntimeTypeClassifierTests
{
    [Fact]
    public void ASealedClassAndStringHaveNoOtherClass()
    {
        Assert.True(IsSole(Text));
        Assert.True(IsSole(Class("Lone")));
        Assert.True(IsSole(Generic("LoneBox", Text)));
    }

    [Fact]
    public void OtherTypesMayHoldAnotherClass()
    {
        Assert.False(IsSole(Class("Animal")));
        Assert.False(IsSole(Class("SealedInterface")));
        Assert.False(IsSole(Anything));
        Assert.False(IsSole(Struct("Lone")));
        Assert.False(IsSole(CliTypeIdentity.SzArray(Class("Lone"))));
    }

    [Fact]
    public void AVariantDelegateCountsOnlyWithValueArguments()
    {
        Assert.True(IsSole(Generic("Func", Int)));
        Assert.False(IsSole(Generic("Func", Text)));
        // A definition whose variances outnumber the arguments given is read as far as both go.
        Assert.True(IsSole(Generic("Longer", Int)));
    }

    [Fact]
    public void ItsServiceAndTypeAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new SoleRuntimeTypeClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => IsSole(null!));
    }

    private static bool IsSole(CliTypeIdentity type) => new SoleRuntimeTypeClassifier(new Definitions(
        ("Lone", Sealed),
        ("LoneBox", Variant(CliGenericVariance.Invariant)),
        ("SealedInterface", static definition => definition with { IsSealed = true, IsInterface = true }),
        ("Func", Variant(CliGenericVariance.Covariant)),
        ("Longer", Variant(CliGenericVariance.Contravariant, CliGenericVariance.Covariant)))).IsSole(type);
}
