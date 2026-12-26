// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class ValueSetAnalyzerTests
{
    private static readonly MethodInstanceModel First = Method(70, "First", Program, true, NoResult);
    private static readonly FieldInstanceModel Root = Field(51, Node, "Root", Node, isStatic: true);
    private static readonly FieldInstanceModel Other = Field(52, Node, "Other", Node, isStatic: true);

    // Main stores 3 in Node.Default, null in Root and an object in Other, and calls First only where Default is 4.
    [Fact]
    public void ReportsWhatEachWayOfFollowingLeavesOut()
    {
        var main = Body(Main, [], Number(3), With(CilOperation.StoreStaticField, StaticKind),
            Op(CilOperation.LoadNull), With(CilOperation.StoreStaticField, Root),
            new(0, 1, CilOperation.LoadString, new CilOperand.UserString("s")), With(CilOperation.StoreStaticField, Other),
            With(CilOperation.LoadStaticField, StaticKind), Number(4), To(CilOperation.BranchIfNotEqual, 11),
            Op(CilOperation.Nop), With(CilOperation.Call, First), Op(CilOperation.Return));
        var program = ValidationTestData.Program() with
        {
            EntryPoint = Main.Definition,
            Methods = new[] { main, Body(First, [], Op(CilOperation.Return)) }
                .ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(),
        };

        var report = Analyzer().Analyze(program, ReachabilityRoots.Empty);

        Assert.Equal((2, 12L), (report.Methods, report.Instructions));
        Assert.Equal(["nothing", "enum and bool values", "enum and bool values, and null"], report.Runs.Select(static run => run.Follows));
        Assert.Equal([(2, 12L, 0L), (1, 10L, 1L), (1, 10L, 1L)],
            report.Runs.Select(static run => (run.ReachedMethods, run.RunningInstructions, run.WithheldInstructions)));
        var (all, values, nulls) = (report.Runs[0], report.Runs[1], report.Runs[2]);
        Assert.Empty(all.WithheldArms);
        Assert.Empty(all.UnreachedMethods);
        Assert.Equal(new ValueSetArm(Main.CanonicalName, 8, 9, "{0, 3}", "{4}"), Assert.Single(values.WithheldArms));
        Assert.Equal([First.CanonicalName], values.UnreachedMethods);
        Assert.Equal([new($"{Node.CanonicalName}.Default", "{0, 3}")], values.Fields);
        // A reference field is listed only where it is never anything but null.
        Assert.Equal([$"{Node.CanonicalName}.Default", $"{Node.CanonicalName}.Root"], nulls.Fields.Select(static field => field.Field));
        Assert.True(values.Nodes > 0);
    }

    [Fact]
    public void AFieldOfUnknownValuesSaysWhy()
    {
        var program = ValidationTestData.Program() with
        {
            EntryPoint = Main.Definition,
            Methods = new[] { Body(Main, [], With(CilOperation.LoadStaticField, StaticKind), Op(CilOperation.Pop), Op(CilOperation.Return)) }
                .ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(),
        };
        var report = Analyzer("the runtime").Analyze(program, ReachabilityRoots.Empty);
        Assert.Equal("any: the runtime", Assert.Single(report.Runs[1].Fields).Values);
    }

    // Only a static field needs its class constructor, and only one with a descriptor can be read by it.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ADescribedStaticFieldsClassConstructorRuns(bool isStatic, bool runs)
    {
        var classConstructor = Method(71, ".cctor", Node, true, NoResult);
        var field = isStatic ? StaticKind : KindField;
        var program = ValidationTestData.Program() with
        {
            EntryPoint = Main.Definition,
            Methods = new[]
            {
                Body(Main, [], Number(3), With(CilOperation.Call, Take), Op(CilOperation.Pop), Op(CilOperation.Return)),
                Body(classConstructor, [], Op(CilOperation.Return)),
            }.ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(),
            FieldDescriptors = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
        };
        var report = Analyzer(intrinsic: RuntimeIntrinsic.MemberReadField).Analyze(program, ReachabilityRoots.Empty);
        Assert.Equal(runs, !report.Runs[0].UnreachedMethods.Contains(classConstructor.CanonicalName));
    }

    private static ValueSetAnalyzer Analyzer(string? unseen = null, RuntimeIntrinsic? intrinsic = null) => new(new ValueFlowRunner(new NoViews(), new Unseen(unseen), new NoneSet(),
        new ValueFlowEngineFactory(Summarizers(), new MakeableTypeFinder(new Calls()), new Definitions(), new ArgumentTypeReader(), new Intrinsics(intrinsic), new EntryCalled())),
        new ValueSetRunReporter(new WithheldArmFinder()));

    private sealed class NoViews : IViewedTypeFinder
    {
        public IReadOnlySet<(CliTypeIdentity Type, bool Statics)> Find(IReceiverFlowProgramView view) =>
            ImmutableHashSet<(CliTypeIdentity Type, bool Statics)>.Empty;
    }

    private sealed class Unseen(string? reason) : IUnseenFieldValueReaderFactory, IUnseenFieldValueReader
    {
        public IUnseenFieldValueReader Create(ReachableProgram program, IReadOnlySet<(CliTypeIdentity Type, bool Statics)> viewed) => this;

        public string? Read(ValueField field) => reason;
    }

    private sealed class NoneSet : IAlwaysSetFieldFinder, IMembership<EntityKey>
    {
        public IMembership<EntityKey> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies) => this;

        public bool Contains(EntityKey item) => false;
    }

    // What Take is.
    private sealed class Intrinsics(RuntimeIntrinsic? known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = known.GetValueOrDefault();
            return known is not null && method == Take.Definition.Key;
        }
    }
}
