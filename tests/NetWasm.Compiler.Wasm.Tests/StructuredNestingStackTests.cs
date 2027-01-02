// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Wasm.Tests;

// The browser compiler runs on the engine's stack, and structured code nests as deep as its source does (a switch
// through a table nests a labeled block per distinct target). No pass over the structured code may add frames per
// nesting level: each walk below throws at the bottom of a shallow and of a deep nesting from the same frame depth.
public sealed class StructuredNestingStackTests
{
    private const int Shallow = 10;
    private const int Deep = 110;

    public static TheoryData<StructuredNesting> Containers => [.. Enum.GetValues<StructuredNesting>()];

    [Theory]
    [MemberData(nameof(Containers))]
    public void EmissionCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => StructuredControlFlowEmitterTests.CreateEmitter().Emit(
            new EmitterTestSupport.RecordingInstructionWriter(), method, method.Body,
            StructuredControlFlowEmitterTests.CreateContext(),
            (_, _, _) => new ConditionValue(0, CliValueKind.I4), (_, _, _, _, _, _) => { },
            null, null, null, null));

    [Theory]
    [MemberData(nameof(Containers))]
    public void ExceptionGroupEnumerationCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => _ = ExceptionGroupShapes.Enumerator().Enumerate(InAGroup(method)).ToList());

    [Theory]
    [MemberData(nameof(Containers))]
    public void LoopRegionCollectionCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => StructuredLoopRegions.Collect(method));

    [Theory]
    [MemberData(nameof(Containers))]
    public void LoopDepthMeasurementCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => new StructuredLoopDepthMeasurer().Measure(method.Body));

    [Theory]
    [MemberData(nameof(Containers))]
    public void ArrayMetadataCachingPlanCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container,
            method => new ArrayMetadataCachingPlanner(new UnusedArguments(), UnmarkedOrigins.Instance, new RepeatedArrayStoreFinder(new RepeatedCodeReader(), new LoopArrayReadFinder()), new ArrayFirstAccessFinder(), new ArrayLoopEntryReadFinder()).Plan(method, enabled: true));

    [Theory]
    [MemberData(nameof(Containers))]
    public void FilterInstructionEnumerationCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => _ = new FilterBodyReader().Read(method, method.Body).ToList());

    public static TheoryData<GroupNesting> GroupNestings => [.. Enum.GetValues<GroupNesting>()];

    // Each group nests the next where a try can: as a group of its protected parts (a try directly in a try), in a body
    // of its protected code, in its catch or finally handler, or in its continuation. The structured emitter holds the
    // nesting (ExceptionRegionWork): neither it nor the exception region emitter may add frames per try.
    [Theory]
    [MemberData(nameof(GroupNestings))]
    public void ExceptionGroupEmissionCostsNoFrameALevel(GroupNesting nesting) =>
        Assert.Equal(
            new StackTrace(ThrowsAtTheBottomOfTheGroups(nesting, Shallow)).FrameCount,
            new StackTrace(ThrowsAtTheBottomOfTheGroups(nesting, Deep)).FrameCount);

    [Theory]
    [MemberData(nameof(GroupNestings))]
    public void NestedExceptionGroupEnumerationCostsNoFrameALevel(GroupNesting nesting) =>
        Assert.Equal(
            new StackTrace(StructuredNestingFixture.ThrownByTheBottom(
                () => _ = ExceptionGroupShapes.Enumerator().Enumerate(NestedGroups(nesting, Shallow, false)).ToList(),
                () => _ = ExceptionGroupShapes.Enumerator().Enumerate(NestedGroups(nesting, Shallow, true)).ToList()))
                .FrameCount,
            new StackTrace(StructuredNestingFixture.ThrownByTheBottom(
                () => _ = ExceptionGroupShapes.Enumerator().Enumerate(NestedGroups(nesting, Deep, false)).ToList(),
                () => _ = ExceptionGroupShapes.Enumerator().Enumerate(NestedGroups(nesting, Deep, true)).ToList()))
                .FrameCount);

    public enum GroupNesting
    {
        ProtectedGroup,
        ProtectedCode,
        CatchHandler,
        FinallyHandler,
        Continuation,
    }

    private static Exception ThrowsAtTheBottomOfTheGroups(GroupNesting nesting, int depth) =>
        StructuredNestingFixture.ThrownByTheBottom(() => EmitGroups(nesting, depth, false), () => EmitGroups(nesting, depth, true));

    // Emits the method's code as ManagedMethodSequenceEmitter does: the structured emitter takes each region to the
    // exception region emitter and emits what that yields.
    private static void EmitGroups(GroupNesting nesting, int depth, bool readable)
    {
        var program = new FakeProgram();
        var imports = WasmRuntimeImports.CreateCatalog();
        var layouts = new RecordingLayoutProvider();
        var method = NestedGroups(nesting, depth, readable, program);
        var groups = method.ExceptionGroups.Values.OrderBy(group => group.TryOffset).ToArray();
        var exceptions = ExceptionRegionEmitterTests.CreateEmitter(program, layouts, imports);
        var metadata = Lookups.Of(ExceptionRegionEmitterTests.CreateModuleData(
            [.. groups.Select(group => (group, false))]).ExceptionMetadata);
        var code = new EmitterTestSupport.RecordingInstructionWriter();
        StructuredControlFlowEmitterTests.CreateEmitter().Emit(
            code,
            method,
            method.Body,
            ExceptionRegionEmitterTests.CreateContext(groups),
            (_, _, _, _) => new ConditionValue(0, CliValueKind.I4),
            (region, context, loopBreak, loopContinue, dispatcherContinue, enclosingLeave) => exceptions.Emit(
                code, method, region, context, metadata, loopBreak, loopContinue, dispatcherContinue, enclosingLeave));
    }

    // Groups nested depth deep, the deepest one's protected code unreadable (or, for the check that the walk reaches it,
    // empty). The method's code is the outermost group.
    private static StructuredMethod NestedGroups(
        GroupNesting nesting,
        int depth,
        bool readable,
        FakeProgram? program = null)
    {
        program ??= new FakeProgram();
        var method = EmitterTestSupport.Structure(
            program,
            program.GetMethod(EmitterTestSupport.EntryKey),
            EmitterTestSupport.I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            EmitterTestSupport.I(1, CilOperation.Return));
        var groups = new StructuredExceptionGroup[depth];
        var bottom = readable ? StructuredSequence.Empty : new StructuredSequence(default);
        for (var level = depth - 1; level >= 0; level--)
        {
            var inner = level == depth - 1 ? null : groups[level + 1];
            var region = inner is null
                ? StructuredSequence.Empty
                : new StructuredSequence([new StructuredExceptionRegion(inner.Id, null)]);
            StructuredExceptionPart protectedPart = inner is null
                ? new StructuredExceptionCode(bottom)
                : nesting switch
                {
                    GroupNesting.ProtectedGroup => new StructuredNestedExceptionGroup(inner.Id),
                    GroupNesting.ProtectedCode => new StructuredExceptionCode(region),
                    _ => new StructuredExceptionCode(StructuredSequence.Empty),
                };
            var handler = nesting is GroupNesting.CatchHandler or GroupNesting.FinallyHandler ? region : StructuredSequence.Empty;
            var clause = nesting == GroupNesting.FinallyHandler
                ? ExceptionRegionEmitterTests.Clause(CilExceptionRegionKind.Finally, null, handler)
                : ExceptionRegionEmitterTests.Clause(CilExceptionRegionKind.Catch, EmitterTestSupport.TypeKey, handler);
            var continuation = nesting == GroupNesting.Continuation ? region : StructuredSequence.Empty;
            groups[level] = ExceptionRegionEmitterTests.Group(
                level,
                1,
                [protectedPart],
                [clause],
                clause.Kind == CilExceptionRegionKind.Finally
                    ? []
                    : [ExceptionRegionEmitterTests.Continuation(1000 + level, continuation)]) with
            {
                Parent = level == 0 ? null : new StructuredExceptionGroupId(level - 1),
            };
        }

        return ExceptionRegionEmitterTests.WithGroups(method, groups) with
        {
            Body = new StructuredSequence([new StructuredExceptionRegion(groups[0].Id, null)]),
            TopLevelExceptionGroups = [groups[0].Id],
        };
    }

    // A tiered-up method may inline a frame, so the deep count is compared with the shallow one, never with a constant.
    private static void AssertNoFrameALevel(StructuredNesting container, Action<StructuredMethod> walk) =>
        Assert.Equal(
            new StackTrace(StructuredNestingFixture.ThrowsAtTheBottom(container, Shallow, walk)).FrameCount,
            new StackTrace(StructuredNestingFixture.ThrowsAtTheBottom(container, Deep, walk)).FrameCount);

    // The enumerator walks only the code of exception groups, so the nesting goes in one's protected code.
    private static StructuredMethod InAGroup(StructuredMethod method)
    {
        var id = new StructuredExceptionGroupId(0);
        return method with
        {
            Body = StructuredSequence.Empty,
            TopLevelExceptionGroups = [id],
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty.Add(
                id,
                new StructuredExceptionGroup(id, null, 0, 1, [new StructuredExceptionCode(method.Body)], [], [], null, null)),
        };
    }

    private sealed class UnusedArguments : IArgumentSignatureTypeResolver
    {
        public CliTypeIdentity Resolve(StructuredMethodHeader header, int index) =>
            throw new InvalidOperationException("The walk resolved an argument.");
    }
}
