// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Metadata.PlatformGuards;
using NetWasm.Compiler.Metadata.Tests.PlatformGuards;
using static NetWasm.Compiler.Metadata.Tests.PlatformGuards.PlatformImages;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class PlatformGuardPlannerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProvesDirectAndDebugLocalBooleanBranches(bool throughLocal)
    {
        using var image = new PEReader(new MemoryStream(Image("NetWasm.CoreLib")));
        var source = Snapshot(image.GetMetadataReader());
        byte[] bytes = throughLocal
            ? [0x28, 1, 0, 0, 0x0a, 0x0a, 0x06, 0x2d, 3, 0x1f, 42, 0x2a, 0x16, 0x2a]
            : [0x28, 1, 0, 0, 0x0a, 0x2d, 3, 0x1f, 42, 0x2a, 0x16, 0x2a];
        var planner = Planner();

        var result = planner.Plan(source, bytes, []);

        Assert.NotNull(result);
        var branch = throughLocal ? 7 : 5;
        Assert.Equal(branch + 2, result.BranchTargets[branch]);
        Assert.Equal(0, result.FalseCalls[0]);
        Assert.DoesNotContain(branch + 5, result.LiveOffsets);
    }

    // Debug IL joins `IsWindows() || IsLinux()` before testing it: once the first check's true arm is proven dead, the
    // join has only the second check's way in, so a later round proves the test and the body is gone.
    [Fact]
    public void ALaterRoundProvesATestAJoinOnlyTheProofReaches()
    {
        using var image = new PEReader(new MemoryStream(PlatformImage("NetWasm.CoreLib",
            new PlatformMember("System", "OperatingSystem", "IsWindows"))));
        byte[] bytes = [0x28, 1, 0, 0, 0x0a, 0x2d, 7, 0x28, 1, 0, 0, 0x0a, 0x2b, 1, 0x17, 0x2d, 3, 0x1f, 42, 0x2a, 0x16,
            0x2a];

        var plan = Planner().Plan(Snapshot(image.GetMetadataReader()), bytes, []);

        Assert.NotNull(plan);
        Assert.Equal(7, plan.BranchTargets[5]);
        Assert.Equal(17, plan.BranchTargets[15]);
        Assert.DoesNotContain(14, plan.LiveOffsets);
        Assert.DoesNotContain(20, plan.LiveOffsets);
    }

    // A join another live path also reaches may bring a true value, so a proof stops there.
    [Fact]
    public void AJoinAnotherLivePathReachesProvesNothing()
    {
        using var image = new PEReader(new MemoryStream(PlatformImage("NetWasm.CoreLib",
            new PlatformMember("System", "OperatingSystem", "IsWindows"))));
        byte[] bytes = [0x02, 0x2d, 7, 0x28, 1, 0, 0, 0x0a, 0x2b, 1, 0x17, 0x2d, 3, 0x1f, 42, 0x2a, 0x16, 0x2a];

        Assert.Null(Planner().Plan(Snapshot(image.GetMetadataReader()), bytes, []));
    }

    [Fact]
    public void InputThatIsNotReadableOrHoldsNoFalseCallIsLeftToTheDecoder()
    {
        using var image = new PEReader(new MemoryStream(Image("NetWasm.CoreLib")));
        var source = Snapshot(image.GetMetadataReader());

        Assert.Null(Planner().Plan(source, [], []));
        Assert.Null(Planner().Plan(source, [0xfe], []));
        Assert.Null(Planner().Plan(source, [0x2a], []));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(source, null!, []));
    }

    // A false call whose value nothing tests proves no branch; a try handler between instructions ends the plan.
    [Fact]
    public void NoProvenBranchOrNoLiveSetMakesNoPlan()
    {
        using var image = new PEReader(new MemoryStream(Image("NetWasm.CoreLib")));
        var source = Snapshot(image.GetMetadataReader());

        Assert.Null(Planner().Plan(source, [0x28, 1, 0, 0, 0x0a, 0x2a], []));
        Assert.Null(Planner().Plan(source, [0x28, 1, 0, 0, 0x0a, 0x2d, 3, 0x1f, 42, 0x2a, 0x16, 0x2a],
            [Region(ExceptionRegionKind.Catch, 7, 2, 8, 2)]));
    }

    [Theory]
    [InlineData("instructions")]
    [InlineData("falseCallFinder")]
    [InlineData("liveFinder")]
    [InlineData("predecessorFinder")]
    [InlineData("prover")]
    public void CollaboratorsAreRequired(string missing)
    {
        var successors = new GuardedSuccessorResolver();

        Assert.Throws<ArgumentNullException>(missing, () => new PlatformGuardPlanner(
            missing == "instructions" ? null! : RawCilReaders.Create(),
            missing == "falseCallFinder" ? null! : new PlatformFalseCallFinder(),
            missing == "liveFinder" ? null! : new LiveInstructionFinder(successors),
            missing == "predecessorFinder" ? null! : new LivePredecessorFinder(successors),
            missing == "prover" ? null! : new GuardBranchProver()));
    }

    private static IPlatformGuardPlanner Planner() => PlatformGuardPlannerFactory.Create(RawCilReaders.Create());
}
