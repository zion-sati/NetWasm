// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class CallClassifierTests
{
    private static readonly AssemblyIdentity Core = new(CoreLibrary.Name);

    [Theory]
    [InlineData("ToString", "Enum", true)]
    [InlineData("GetHashCode", "Object", true)]
    [InlineData("Equals", "ValueType", true)]
    [InlineData("CompareTo", "Boolean", true)]
    [InlineData("HasFlag", "Enum", true)]
    [InlineData("ToString", "Int32", false)]
    [InlineData("MemberwiseClone", "Object", false)]
    public void ReadsItsReceiverOnly(string name, string type, bool expected) => Assert.Equal(expected,
        new ReceiverReadingCallClassifier().Classify(Method(1, name, CliTypeIdentity.Named(Core, "System", type, false), false, NoResult)));

    // The same names on the program's own type may write.
    [Fact]
    public void APrimitivesMembersReadItAndAProgramTypesMayNot()
    {
        var classifier = new ReceiverReadingCallClassifier();
        Assert.True(classifier.Classify(Method(1, "ToString", AnyObject, false, NoResult)));
        Assert.True(classifier.Classify(Method(1, "ToString", Bool, false, NoResult)));
        Assert.False(classifier.Classify(Method(1, "ToString", Node, false, NoResult)));
    }

    [Fact]
    public void ADelegatesInvokeRunsWhatItWasMadeWith()
    {
        var classifier = new DelegateInvokeClassifier(new DelegateTypes());
        Assert.True(classifier.Classify(Invoke));
        Assert.False(classifier.Classify(Method(1, "Combine", Callback, false, NoResult)));
        Assert.False(classifier.Classify(Method(1, "Invoke", Node, false, NoResult)));
    }

    [Fact]
    public void ACallGivesWhatItsCalleeOrItsTargetsDo()
    {
        var results = new CallResultReader(Types(), new DelegateInvokeClassifier(new DelegateTypes()), new LaterAnsweredQueryClassifier(new ProgramFacts()));
        Assert.Equal(ValueNodeKey.Return(Take), results.Read(Take, null).Node);
        Assert.Equal(new ValueNodeKey(ValueNodeKind.Result, "site"), results.Read(Take, "site").Node);
        Assert.Equal("a delegate's result", results.Read(Invoke, null).Cause);
        // What the IL returns stands only until the compiler knows the whole program.
        Assert.Equal("a query the compiler answers later", results.Read(Method(1, ProgramFacts.Query, Node, false, Bool), null).Cause);
        Assert.Equal(ValueSource.Unfollowed, results.Read(Method(1, "Count", Node, false, Int), null));
    }

    // A query's answer, an intrinsic's code and what a delegate was made with are not the bodies the analysis reads.
    [Fact]
    public void ACallEndsWhenItsCalleeOrATargetDoesUnlessAnotherBodyRuns()
    {
        var ends = new CallEndReader(new DelegateInvokeClassifier(new DelegateTypes()), new LaterAnsweredQueryClassifier(new ProgramFacts()),
            new Intrinsic(MakeLeaf));
        Assert.Equal(ValueNodeKey.End(Take), ends.Read(Take, null)!.Node);
        Assert.Equal(ValueNodeKey.End("site"), ends.Read(Read, "site")!.Node);
        foreach (var site in new[] { null, "site" })
        {
            Assert.Null(ends.Read(Invoke, site));
            Assert.Null(ends.Read(Method(1, ProgramFacts.Query, Node, false, Bool), site));
            Assert.Null(ends.Read(MakeLeaf, site));
        }
    }

    [Theory]
    [InlineData(CliValueKind.I4, false, true)]
    [InlineData(CliValueKind.ManagedReference, false, false)]
    [InlineData(CliValueKind.ManagedReference, true, true)]
    [InlineData(CliValueKind.I8, true, false)]
    public void AStackCarriesIntegersAndFollowedReferences(CliValueKind kind, bool followsReferences, bool expected) =>
        Assert.Equal(expected, new CarriedSlotClassifier(followsReferences).Classify(kind));

    private sealed class Intrinsic(MethodInstanceModel method) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey key, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return key == method.Definition.Key;
        }
    }
}
