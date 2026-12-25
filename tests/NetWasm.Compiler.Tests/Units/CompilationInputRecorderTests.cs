// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Analysis.Constants;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Units;

using static EarlyCutoffFixtures;

// What a compile keeps of its inputs for the next compile, over fakes of what it keeps and what it reports.
public sealed class CompilationInputRecorderTests
{
    private readonly Committer _committer = new();
    private readonly Attacher _attacher = new();
    private readonly Reports _reports = new();
    private readonly Cutoffs _judge = new();
    private readonly Suspended _suspensions = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new CompilationInputRecorder(
            missing == 0 ? null! : _committer,
            missing == 1 ? null! : _attacher,
            missing == 2 ? null! : _reports,
            missing == 3 ? null! : _judge,
            missing == 4 ? null! : _suspensions));

    [Fact]
    public void RejectsAMissingObservationOrProgram()
    {
        Assert.Throws<ArgumentNullException>(() => Recorder().Record(null!));
        Assert.Throws<ArgumentNullException>(() => Recorder().Record(Observation(Inputs(10), Inputs(11)), null!));
    }

    // A compile the early cutoff served keeps its inputs with the contributions the last compile recorded.
    [Fact]
    public void ACutoffCompileKeepsItsInputsWithTheLastCompilesContributions()
    {
        var observation = Observation(Inputs(10, contribution: 5) with { Suspensions = _suspensions.Collected }, Inputs(11));

        Recorder().Record(observation);

        var commit = Assert.Single(_committer.Commits);
        Assert.Equal("units", commit.Location);
        Assert.Equal(observation.Report, commit.Report);
        Assert.Equal(CompilationInputsFormat.Write(observation.Current with { Contributions = observation.Previous.Contributions, Items = observation.Previous.Items, Suspensions = _suspensions.Collected }), commit.Inputs);
        Assert.Equal(0, _attacher.Asked);
    }

    [Fact]
    public void NoObservationKeepsNothing()
    {
        Recorder().Record(null, Program());

        Assert.Empty(_committer.Commits);
        Assert.Equal(0, _attacher.Asked);
    }

    [Fact]
    public void ACompileKeepsItsInputsWithWhatEachMethodContributedAndTheReports()
    {
        var observation = Observation(Inputs(10), Inputs(11)) with { };
        var program = Program();

        Recorder().Record(observation, program);

        var commit = Assert.Single(_committer.Commits);
        Assert.Equal("units", commit.Location);
        var kept = _attacher.Attached! with { Suspensions = _suspensions.Collected };
        Assert.Equal(CompilationInputsFormat.Write(kept), commit.Inputs);
        Assert.Same(observation, _suspensions.AskedInputs);
        Assert.Same(program, _suspensions.AskedProgram);
        Assert.Equal(observation.Report + "contribution report\n" + "early cutoff: yes (judged)\n", commit.Report);
        Assert.Same(observation.Current, _attacher.AskedCurrent);
        Assert.Same(program, _attacher.AskedProgram);
        Assert.Same(observation.Previous, _reports.AskedPrevious);
        Assert.Equal(kept, _reports.AskedCurrent);
        Assert.Same(observation.Changes, _reports.AskedChanges);
        Assert.Same(observation, _judge.AskedObservation);
        Assert.Equal(kept, _judge.AskedCurrent);
    }

    private CompilationInputRecorder Recorder() => new(_committer, _attacher, _reports, _judge, _suspensions);

    private static ReachableProgram Program() => SoleAllocatedTypeFixtures.Program(SoleAllocatedTypeFixtures.Trivial());

    private sealed class Suspended : IKeptSuspensionReader
    {
        public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Collected { get; } =
            new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["App::Load"] = [new(1, "Call Fetch", "")] }.ToFrozenDictionary();

        public CompilationInputObservation? AskedInputs { get; private set; }

        public ReachableProgram? AskedProgram { get; private set; }

        public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Read(CompilationInputObservation inputs, ReachableProgram program)
        {
            AskedInputs = inputs;
            AskedProgram = program;
            return Collected;
        }
    }

    private sealed class Committer : IUnitInputsCommitter
    {
        public List<(string Location, byte[] Inputs, string Report)> Commits { get; } = [];

        public void Commit(string location, byte[] inputs, string report) => Commits.Add((location, inputs, report));
    }

    private sealed class Attacher : IMethodContributionAttacher
    {
        public int Asked { get; private set; }

        public CompilationInputs? AskedCurrent { get; private set; }

        public ReachableProgram? AskedProgram { get; private set; }

        public CompilationInputs? Attached { get; private set; }

        public CompilationInputs Attach(CompilationInputs current, ReachableProgram program)
        {
            Asked++;
            AskedCurrent = current;
            AskedProgram = program;
            return Attached = current with { Contributions = Inputs(1, contribution: 2).Contributions };
        }
    }

    private sealed class Reports : IContributionReportWriter
    {
        public CompilationInputs? AskedPrevious { get; private set; }

        public CompilationInputs? AskedCurrent { get; private set; }

        public CompilationInputChanges? AskedChanges { get; private set; }

        public string Describe(CompilationInputs previous, CompilationInputs current, CompilationInputChanges changes)
        {
            AskedPrevious = previous;
            AskedCurrent = current;
            AskedChanges = changes;
            return "contribution report\n";
        }
    }

    private sealed class Cutoffs : IEarlyCutoffJudge
    {
        public CompilationInputObservation? AskedObservation { get; private set; }

        public CompilationInputs? AskedCurrent { get; private set; }

        public EarlyCutoffVerdict Judge(CompilationInputObservation observation, CompilationInputs current)
        {
            AskedObservation = observation;
            AskedCurrent = current;
            return new(true, "judged");
        }
    }
}
