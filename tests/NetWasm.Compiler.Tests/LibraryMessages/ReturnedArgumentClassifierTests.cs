// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.LibraryMessages.LookupBodies;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// .NET's lookup gives its key back where the project uses resource keys, and reads the string table where it does not.
public sealed class ReturnedArgumentClassifierTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALookupReturnsItsKeyWhereTheProjectUsesKeys(bool usingKeys) =>
        Assert.Equal(usingKeys, Classifier(usingKeys).Classify(LookupBody()));

    [Fact]
    public void ANopBeforeTheReturnIsPassedOver() => Assert.True(Classifier().Classify(Body(Argument(0), Nop(), Return())));

    [Fact]
    public void ABodyThatDoesMoreIsNotOne()
    {
        Assert.False(Classifier().Classify(Body(Argument(1), Return())));
        Assert.False(Classifier().Classify(Body(Argument(0), Call(Method("Change")), Return())));
        Assert.False(Classifier().Classify(Body(Argument(0))));
        Assert.False(Classifier().Classify(Body(Nop())));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => Classifier().Classify(null!));
    }

    private static ReturnedArgumentClassifier Classifier(bool usingKeys = true) => new(SwitchDecidedEntryFinderTests.Finder(usingKeys));
}
