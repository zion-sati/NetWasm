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
    private static readonly Guid Compile = Guid.NewGuid();

    // Of no bytes, whose fingerprint is XXH3-128's for them.
    private static readonly OlderImage Older = new("App", new(0x99AA06D3014798D8, 0x6001C324468D497F), [], [0x02000004]);

    private readonly List<string> _writes = [];
    private readonly Committer _committer;
    private readonly Attacher _attacher = new();
    private readonly Reports _reports = new();
    private readonly Cutoffs _judge = new();
    private readonly Suspended _suspensions = new();

    public CompilationInputRecorderTests() => _committer = new(_writes);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new CompilationInputRecorder(
            missing == 5 ? null! : new Invalidator(_writes),
            missing == 0 ? null! : new CompilationInputCommitter(_committer),
            missing == 1 ? null! : _attacher,
            missing == 2 ? null! : _reports,
            missing == 3 ? null! : _judge,
            missing == 4 ? null! : _suspensions));

    [Fact]
    public void RejectsAMissingObservationOrProgram()
    {
        Assert.Throws<ArgumentNullException>("observation", () => Recorder().Record(null!, Written));
        Assert.Throws<ArgumentNullException>("suspensions", () => Recorder().Record(Observation(Inputs(10), Inputs(11)), (FrozenDictionary<string, ImmutableArray<SuspensionPoint>>)null!));
        Assert.Throws<ArgumentNullException>(() => Recorder().Record(Observation(Inputs(10), Inputs(11)), (ReachableProgram)null!));
    }

    // A compile the early cutoff served keeps its inputs with the contributions the last compile recorded.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACutoffCompileKeepsItsInputsWithTheLastCompilesContributions(bool startsAgain)
    {
        var observation = Observation(Inputs(10, contribution: 5), Inputs(11)) with { Compile = Compile, StartsAgain = startsAgain };

        Recorder().Record(observation, Written);

        var commit = Assert.Single(_committer.Commits);
        Assert.Equal("units", commit.Location);
        Assert.Equal(observation.Report, commit.Report);
        Assert.Equal(CompilationInputsFormat.Write(observation.Current with { Contributions = observation.Previous.Contributions, Items = observation.Previous.Items, Suspensions = _suspensions.Collected }), commit.Inputs.Bytes);
        Assert.Equal(Compile, commit.Inputs.Compile);
        // It wrote some of the methods, so it knows where calls wait in those alone.
        Assert.Equal(observation with { StartsAgain = false }, _suspensions.AskedInputs);
        Assert.Same(Written, _suspensions.AskedWritten);
        Assert.Equal(0, _attacher.Asked);
        Assert.Equal(["invalidate units", "commit units"], _writes);
    }

    // The objects of a type that is gone went with the program that had them.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnOlderFileIsKeptUntilTheProgramStartsAgain(bool served, bool startsAgain)
    {
        var observation = Observation(Inputs(10), Inputs(11) with { OlderImages = [Older] }) with { StartsAgain = startsAgain };

        if (served) Recorder().Record(observation, Written);
        else Recorder().Record(observation, Program());

        Assert.Equal(startsAgain ? [] : [Older.Content], CompilationInputsFormat.Read(Assert.Single(_committer.Commits).Inputs.Bytes).OlderImages.Select(static image => image.Content));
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
        var observation = Observation(Inputs(10), Inputs(11)) with { Compile = Compile };
        var program = Program() with { Suspensions = Written };

        Recorder().Record(observation, program);

        var commit = Assert.Single(_committer.Commits);
        Assert.Equal("units", commit.Location);
        var kept = _attacher.Attached! with { Suspensions = _suspensions.Collected };
        Assert.Equal(CompilationInputsFormat.Write(kept), commit.Inputs.Bytes);
        Assert.Equal(Compile, commit.Inputs.Compile);
        Assert.Same(observation, _suspensions.AskedInputs);
        Assert.Same(Written, _suspensions.AskedWritten);
        Assert.Equal(observation.Report + "contribution report\n" + "early cutoff: yes (judged)\n", commit.Report);
        Assert.Same(observation.Current, _attacher.AskedCurrent);
        Assert.Same(program, _attacher.AskedProgram);
        Assert.Same(observation.Previous, _reports.AskedPrevious);
        Assert.Equal(kept, _reports.AskedCurrent);
        Assert.Same(observation.Changes, _reports.AskedChanges);
        Assert.Same(observation, _judge.AskedObservation);
        Assert.Equal(kept, _judge.AskedCurrent);
        // No compile is kept while the inputs are not those of it.
        Assert.Equal(["invalidate units", "commit units"], _writes);
    }

    // The report says already why the last compile served nothing; the inputs alone may allow what it could not do.
    [Fact]
    public void ACompileTheLastOneDeclinedToServeIsNotJudgedAgain()
    {
        var observation = Observation(Inputs(10), Inputs(11)) with { IsDeclined = true };

        Recorder().Record(observation, Program());

        Assert.Equal(observation.Report + "contribution report\n", Assert.Single(_committer.Commits).Report);
        Assert.Null(_judge.AskedObservation);
    }

    private static readonly FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Written =
        new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["App::Added"] = [new(1, "yield", "")] }.ToFrozenDictionary();

    private CompilationInputRecorder Recorder() => new(new Invalidator(_writes), new CompilationInputCommitter(_committer), _attacher, _reports, _judge, _suspensions);

    private static ReachableProgram Program() => SoleAllocatedTypeFixtures.Program(SoleAllocatedTypeFixtures.Trivial());

    private sealed class Suspended : IKeptSuspensionReader
    {
        public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Collected { get; } =
            new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["App::Load"] = [new(1, "Call Fetch", "")] }.ToFrozenDictionary();

        public CompilationInputObservation? AskedInputs { get; private set; }

        public FrozenDictionary<string, ImmutableArray<SuspensionPoint>>? AskedWritten { get; private set; }

        public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Read(CompilationInputObservation inputs, FrozenDictionary<string, ImmutableArray<SuspensionPoint>> written)
        {
            AskedInputs = inputs;
            AskedWritten = written;
            return Collected;
        }
    }

    private sealed class Invalidator(List<string> writes) : IUnitKeptCompileInvalidator
    {
        public void Invalidate(string location) => writes.Add("invalidate " + location);
    }

    private sealed class Committer(List<string> writes) : IUnitInputsCommitter
    {
        public List<(string Location, UnitKeptInputs Inputs, string Report)> Commits { get; } = [];

        public void Commit(string location, UnitKeptInputs inputs, string report)
        {
            writes.Add("commit " + location);
            Commits.Add((location, inputs, report));
        }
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
