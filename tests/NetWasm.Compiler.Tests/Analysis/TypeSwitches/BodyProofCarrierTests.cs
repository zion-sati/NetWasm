// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A rewrite that keeps every instruction's offset keeps the proofs of the instructions it rewrote.
public sealed class BodyProofCarrierTests
{
    private readonly BodyProofCarrier _carrier = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var body = Body(Instruction(0, CilOperation.Return));

        Assert.Throws<ArgumentNullException>(() => _carrier.Carry(null!, body));
        Assert.Throws<ArgumentNullException>(() => _carrier.Carry(body, null!));
    }

    [Fact]
    public void AProofOfTheSourceInstructionsDescribesTheRewrittenOnes()
    {
        var source = Body(Instruction(0, CilOperation.Return));
        var bounds = new ArrayBoundsProof(source.Instructions, [], [], []);
        var checks = new IntegerCheckProof(source.Instructions, [], []);
        var rewritten = Rewrite(source with { ArrayBoundsProof = bounds, IntegerCheckProof = checks });

        var carried = _carrier.Carry(source with { ArrayBoundsProof = bounds, IntegerCheckProof = checks }, rewritten);

        Assert.True(carried.ArrayBoundsProof!.Instructions == carried.Instructions);
        Assert.True(carried.IntegerCheckProof!.Instructions == carried.Instructions);
    }

    [Fact]
    public void AProofOfOtherInstructionsStaysAsItWas()
    {
        var source = Body(Instruction(0, CilOperation.Return));
        var other = Body(Instruction(0, CilOperation.Return)).Instructions;
        var bounds = new ArrayBoundsProof(other, [], [], []);
        var checks = new IntegerCheckProof(other, [], []);
        var described = source with { ArrayBoundsProof = bounds, IntegerCheckProof = checks };

        var carried = _carrier.Carry(described, Rewrite(described));

        Assert.Same(bounds, carried.ArrayBoundsProof);
        Assert.Same(checks, carried.IntegerCheckProof);
    }

    [Fact]
    public void ABodyWithNoProofsHasNone()
    {
        var source = Body(Instruction(0, CilOperation.Return));

        var carried = _carrier.Carry(source, Rewrite(source));

        Assert.Null(carried.ArrayBoundsProof);
        Assert.Null(carried.IntegerCheckProof);
    }

    private static CilMethodBody Rewrite(CilMethodBody source) =>
        source with { Instructions = [Instruction(0, CilOperation.Nop), Instruction(1, CilOperation.Return)] };
}
