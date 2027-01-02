// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Metadata.Inputs;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// What callers rely on of when a method collects; MethodContributionFingerprinterTests has each instruction that counts.
public sealed class CollectionBehaviorFingerprinterTests
{
    private static readonly CollectionBehaviorFingerprinter Actual =
        new(new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier());

    [Fact]
    public void AllocatingAndReturningAfterItCount()
    {
        InputFingerprint[] fingerprints =
        [
            Actual.Fingerprint(Body(Instruction(0, CilOperation.Return))),
            Actual.Fingerprint(Body(Instruction(0, CilOperation.NewArray), Instruction(1, CilOperation.Throw))),
            Actual.Fingerprint(Body(Instruction(0, CilOperation.NewArray), Instruction(1, CilOperation.Return))),
        ];

        Assert.Equal(3, fingerprints.Distinct().Count());
    }

    // Callers take a replaceable method to collect and return, so its body says nothing more.
    [Fact]
    public void AMethodAPatchMayReplaceHasOneFingerprint()
    {
        var returns = Body(Instruction(0, CilOperation.Return));
        var allocates = Body(Instruction(0, CilOperation.NewArray), Instruction(1, CilOperation.Return));
        var replaceable = Of(new AssemblyMethodClassifier(new HashSet<string> { returns.Method.Definition.Key.Assembly.Name }));
        var fixedBodies = Of(new NoReplaceableMethods());

        Assert.Equal(replaceable.Fingerprint(returns), replaceable.Fingerprint(allocates));
        Assert.Equal(Actual.Fingerprint(returns), fixedBodies.Fingerprint(returns));
        Assert.Equal(Actual.Fingerprint(allocates), fixedBodies.Fingerprint(allocates));
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        Assert.Throws<ArgumentNullException>("returnPaths", () => new CollectionBehaviorFingerprinter(null!, new UnconditionalSafepointClassifier()));
        Assert.Throws<ArgumentNullException>("safepoints", () => new CollectionBehaviorFingerprinter(new CollectionReturnPathAnalyzer(), null!));
        Assert.Throws<ArgumentNullException>("body", () => Actual.Fingerprint(null!));
        Assert.Throws<ArgumentNullException>("methods", () => new ReplaceableMethodCollectionFingerprinter(null!, Actual));
        Assert.Throws<ArgumentNullException>("inner", () => new ReplaceableMethodCollectionFingerprinter(new NoReplaceableMethods(), null!));
        Assert.Throws<ArgumentNullException>("body", () => Of(new NoReplaceableMethods()).Fingerprint(null!));
    }

    private static ReplaceableMethodCollectionFingerprinter Of(IReplaceableMethodClassifier methods) => new(methods, Actual);

    private static ManagedMethodBody Body(params CilInstruction[] code)
    {
        var method = Method("Fixture.Owner", "Resolve", 1);
        return Managed(method, new CilMethodBody(method.Definition, 1, [], [.. code]));
    }
}
