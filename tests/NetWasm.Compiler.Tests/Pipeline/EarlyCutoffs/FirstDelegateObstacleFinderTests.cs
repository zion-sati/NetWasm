// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class FirstDelegateObstacleFinderTests
{
    private const int DelegateType = 0x02000030;
    private static readonly MethodInstanceModel Caller = Method(0x06000001), Other = Method(0x06000003);
    private static readonly MethodInstanceModel OfDelegate = Method(0x06000004) with { Definition = Method(0x06000004).Definition with { DeclaringType = new(App, DelegateType) } };

    [Theory]
    [InlineData(-1, true, true)]
    [InlineData(-1, false, false)]
    [InlineData(0, true, false)]
    [InlineData(8, true, false)]
    public void ADelegateInAProgramThatHasNoneIsAnObstacle(int offset, bool ofDelegate, bool isObstacle) => Assert.Equal(
        isObstacle ? $"{OfDelegate.CanonicalName} is of a delegate, and the program has none" : null,
        new FirstDelegateObstacleFinder().Find(Calling(Other, ofDelegate ? OfDelegate : Other), Objects(offset), Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new FirstDelegateObstacleFinder();
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, Objects(0), Metadata()));
        Assert.Throws<ArgumentNullException>("objects", () => finder.Find(Edited(), null!, Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), Objects(0), null!));
    }

    private static EditedMethods Calling(params MethodInstanceModel[] targets)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        return Edited([analysis with
        {
            Instructions = analysis.Instructions with
            {
                CallSites = [.. targets.Select(static (target, offset) =>
                    new ManagedCallSite(new(new(Caller.CanonicalName), offset), ManagedCallOperation.Direct, new(target.CanonicalName), target, null))],
            },
        }]);
    }

    private static UnitRuntimeObjectLayout Objects(int delegateTarget) => new(4, 8, 4, 8, 12, delegateTarget, 0, 0, 0);

    private static ProgramMetadataServices Metadata() => new(ValidationTestData.Types(), ValidationTestData.Fields(), ValidationTestData.Methods(), ValidationTestData.Symbols(), new Delegates(), null!, new(() => null!))
    { RemainingTypes = new HashSet<EntityKey>() };

    private sealed class Delegates : ITypeClassifier
    {
        public bool IsDelegateType(EntityKey type) => type.MetadataToken == DelegateType;
    }
}
