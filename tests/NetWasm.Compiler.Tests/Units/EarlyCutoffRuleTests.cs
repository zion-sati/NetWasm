// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Units;

// Managed optimizations analyze each method alone at O0 or none, without overrides other than
// the defaults: only then can an edited method's facts be derived from it alone.
public sealed class MethodLocalAnalysisTests
{
    private static readonly CompilerOptions Base = new("app.dll", [], "EntryPoint", "Run", []);

    public static TheoryData<string, bool> Settings => new()
    {
        { "O0", true }, { "none", true }, { "O2", false }, { "default overrides", true }, { "overrides", false },
    };

    [Theory]
    [MemberData(nameof(Settings))]
    public void MethodsAreAnalyzedAloneOnlyWithoutCrossMethodOptimizations(string setting, bool alone) =>
        Assert.Equal(alone, CompilationInputDetector.AnalysesMethodsLocally(setting switch
        {
            "O0" => Base with { Optimization = FinalWasmOptimization.O0 },
            "none" => Base with { Optimization = FinalWasmOptimization.None },
            "O2" => Base with { Optimization = FinalWasmOptimization.O2 },
            "default overrides" => Base with
            {
                Optimization = FinalWasmOptimization.O0,
                OptimizationOverrides = new NetWasm.Compiler.ComponentModel.Optimization.WasmOptimizationOverrides(),
            },
            _ => Base with
            {
                Optimization = FinalWasmOptimization.O0,
                OptimizationOverrides = new NetWasm.Compiler.ComponentModel.Optimization.WasmOptimizationOverrides(
                    NetWasm.Compiler.ComponentModel.Optimization.ManagedInliningHints.Preserve),
            },
        }));
}

// Every analyzed instance of an edited body must add what it added last time: the record of
// a compile, its account and the early cutoff all compare them alike.
public sealed class EditedContributionsTests
{
    private static MethodContributionRecord Record(int token, ulong fingerprint) => new("App", token, new(fingerprint, fingerprint));

    [Fact]
    public void TheEditedBodiesAreEachAssemblysChangedBodies()
    {
        static CompilationInputs Inputs(ulong first, ulong second) => new([
            new("App", new(first, second), new(new(1, 1), new Dictionary<int, InputFingerprint>
            {
                [1] = new(first, first),
                [2] = new(second, second),
            }.ToFrozenDictionary())),
        ]);

        Assert.Equal([("App", 2)], EditedContributions.Bodies(CompilationInputChanges.Between(Inputs(1, 1), Inputs(1, 2))));
    }

    [Fact]
    public void EachInstanceIsKeptChangedOrGone()
    {
        HashSet<(string, int)> edited = [("App", 1), ("App", 2)];
        var previous = new Dictionary<string, MethodContributionRecord>
        {
            ["Kept"] = Record(1, 5),
            ["Changed"] = Record(1, 6),
            ["Gone"] = Record(2, 7),
            ["Untouched"] = Record(3, 8),
        };
        var current = new Dictionary<string, MethodContributionRecord>
        {
            ["Kept"] = Record(1, 5),
            ["Changed"] = Record(1, 9),
            ["New"] = Record(2, 7),
            ["Untouched"] = Record(3, 0),
        };

        var compared = EditedContributions.Compare(edited, previous, current);

        Assert.Equal(1, compared.Kept);
        Assert.Equal(["Changed", "New"], compared.Changed.Order(StringComparer.Ordinal));
        Assert.Equal(["Gone"], compared.Gone);
    }

    [Fact]
    public void AChangedInstanceIsTheObstacleBeforeOneThatWentAway()
    {
        Assert.Null(new EditedContributions(2, [], []).Obstacle);
        Assert.Equal("M changed what it adds to the program", new EditedContributions(0, ["M"], ["N"]).Obstacle);
        Assert.Equal("N is no longer analyzed", new EditedContributions(0, [], ["N"]).Obstacle);
    }
}

// A by-ref analysis that reads the edited method's own effects back through calls cannot be
// replayed alone.
public sealed class ByRefCallGraphTests
{
    private static readonly Dictionary<string, ImmutableArray<string>> Callees = new()
    {
        ["A"] = ["B"],
        ["B"] = ["C", "A"],
        ["C"] = ["M"],
        ["D"] = ["D"],
    };

    [Theory]
    [InlineData("", false)]
    [InlineData("M", true)]
    [InlineData("A", true)]
    [InlineData("D", false)]
    [InlineData("E", false)]
    public void ACallReachesTheMethodThroughAnyNumberOfCalls(string from, bool reaches) =>
        Assert.Equal(reaches, ByRefCallGraph.Reaches(from.Length == 0 ? [] : [from], "M", Callees));
}

// The stack-trace symbols are the last compile's when the current sources number them alike;
// an edited method's own locations may move within its body.
public sealed class EarlyCutoffStackTracesTests
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly EntityKey A = new(App, 0x06000001);
    private static readonly EntityKey B = new(App, 0x06000002);
    private static readonly EntityKey C = new(App, 0x06000003);
    private static readonly EntityKey Generic = new(App, 0x06000004);

    private static ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> Sources(int offset, int line) =>
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty.Add(A, [new(offset, "a.cs", line), new(8, null, 0)]);

    // The numbering the last compile kept, from its sources.
    private static UnitStackTraces Numbering(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources)
    {
        var table = StackTraceSymbolTable.Build([(A, "A"), (B, "B")], [new("G<int>", Generic)], sources);
        return new(new Dictionary<EntityKey, int> { [A] = 1, [B] = 2 }, new Dictionary<string, int> { ["G<int>"] = 3 },
            new Dictionary<string, EntityKey> { ["G<int>"] = Generic },
            StackTraceSymbolTable.Fingerprint(table.Symbols, table.LocationSymbols));
    }

    [Fact]
    public void AnEditedMethodsLocationsMayMoveWithinItsBody()
    {
        var replay = EarlyCutoffStackTraces.Replay(Numbering(Sources(0, 3)), new Methods(), new Names(), Sources(4, 3), [A, B, C]);

        Assert.NotNull(replay);
        Assert.Equal(["A", "B", "G<int>"], replay.Table.Symbols.Take(3).Select(symbol => symbol.Name));
        Assert.Equal([1, 2], replay.EditedLocations.Keys.Order());
        Assert.Equal([4, 8], replay.EditedLocations[1].Value.Select(location => location.Offset));
        Assert.False(replay.EditedLocations[2].Found);
    }

    // A line names a location's symbol, which only the sidecar reads: a location on another line keeps its number
    // and takes the new line's name.
    [Fact]
    public void ALocationOnAnotherLineKeepsTheNumberingUnderTheNewName()
    {
        var replay = EarlyCutoffStackTraces.Replay(Numbering(Sources(0, 3)), new Methods(), new Names(), Sources(0, 4), [A]);

        Assert.NotNull(replay);
        Assert.Equal("A in a.cs:line 4", Assert.Single(replay.Table.Symbols, symbol => symbol.Id == 4).Name);
    }

    // A location that gains a line of its own takes a symbol the last compile did not number.
    [Fact]
    public void ALocationThatGainsALineIsAnotherNumbering() =>
        Assert.Null(EarlyCutoffStackTraces.Replay(Numbering(Sources(0, 3)), new Methods(), new Names(),
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty.Add(A,
                [new(0, "a.cs", 3), new(8, "a.cs", 4)]), [A]));

    // A last compile with no symbols kept no numbering.
    [Fact]
    public void WithoutTheLastCompilesNumberingThereIsNoReplay() =>
        Assert.Null(EarlyCutoffStackTraces.Replay(null, new Methods(), new Names(), Sources(0, 3), [A]));

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, new EntityKey(App, 0x02000001), key == A ? "A" : "B", true, MethodSignatureModel.Create(CliValueKind.Void), 0);
    }

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}

// The build ID is renamed only in the sidecar descriptor the last compile wrote, at the address its
// plan names: a string of the program that reads like the ID is the program's own, and an ID that is
// not found exactly once, there, declines rather than ship a module and sidecars that disagree.
public sealed class SymbolRenamingTests
{
    private const int Descriptor = 1024;
    private const int IdAddress = Descriptor + SidecarDescriptor.BuildIdOffset;
    private static readonly byte[] From = [1, 2, 3, 4];
    private static readonly byte[] To = [9, 8, 7, 6];

    [Fact]
    public void TheDescriptorsIdIsRenamedInPlace()
    {
        // The descriptor meets the data before it, so the two are one segment.
        var module = ModuleWithData((Descriptor - 4, [0xAA, 0xAA, 0xAA, 0xAA, 0, 0, 0, 0, 2, 0, 0, 0, .. From, 0xBB]));
        var expected = ModuleWithData((Descriptor - 4, [0xAA, 0xAA, 0xAA, 0xAA, 0, 0, 0, 0, 2, 0, 0, 0, .. To, 0xBB]));
        Assert.Equal(expected, SymbolRenaming.Rename(module, From, To, Descriptor));
    }

    [Fact]
    public void WithoutADescriptorTheModuleIsUnchangedEvenWhereAStringReadsLikeTheId()
    {
        var module = ModuleWithData((Descriptor, [0, .. From, 5]));
        Assert.Same(module, SymbolRenaming.Rename(module, From, To, descriptorAddress: null));
    }

    [Fact]
    public void AnIdFoundOnceButNotAtTheDescriptorDeclines()
    {
        var module = ModuleWithData((Descriptor, [0, 0, 0, 0, 2, 0, 0, 0, 5, 5, 5, 5]), (4096, [.. From]));
        Assert.Null(SymbolRenaming.Rename(module, From, To, Descriptor));
    }

    [Fact]
    public void AnIdFoundTwiceDeclines()
    {
        var module = ModuleWithData((Descriptor, [0, 0, 0, 0, 2, 0, 0, 0, .. From]), (4096, [.. From]));
        Assert.Null(SymbolRenaming.Rename(module, From, To, Descriptor));
    }

    [Fact]
    public void AnIdNotFoundDeclines() =>
        Assert.Null(SymbolRenaming.Rename(ModuleWithData((Descriptor, [0, 0, 0, 0, 2, 0, 0, 0, 5, 5, 5, 5])), From, To, Descriptor));

    [Fact]
    public void DataIsFoundOnlyWhereOneSegmentHoldsAllOfIt()
    {
        var module = ModuleWithData((IdAddress, [.. From]));
        var at = WasmCodePatcher.DataOffset(module, IdAddress, From.Length);
        Assert.NotNull(at);
        Assert.Equal(From, module.AsSpan(at!.Value, From.Length).ToArray());
        Assert.Null(WasmCodePatcher.DataOffset(module, IdAddress + 1, From.Length));
        Assert.Null(WasmCodePatcher.DataOffset(module, IdAddress - 1, From.Length));
        Assert.Null(WasmCodePatcher.DataOffset([0, 1, 2, 3], IdAddress, From.Length));
    }

    // A module with one active data segment of memory 0 for each pair, as the module encoder writes them.
    private static byte[] ModuleWithData(params (int Address, byte[] Data)[] segments)
    {
        var payload = new List<byte>();
        Unsigned(payload, (uint)segments.Length);
        foreach (var (address, data) in segments)
        {
            payload.Add(0x00);
            payload.Add(0x41);
            Signed(payload, address);
            payload.Add(0x0B);
            Unsigned(payload, (uint)data.Length);
            payload.AddRange(data);
        }
        List<byte> module = [.. " asm"u8.ToArray(), 1, 0, 0, 0, 11];
        Unsigned(module, (uint)payload.Count);
        module.AddRange(payload);
        return [.. module];
    }

    private static void Unsigned(List<byte> output, uint value)
    {
        do
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            output.Add(value == 0 ? next : (byte)(next | 0x80));
        }
        while (value != 0);
    }

    private static void Signed(List<byte> output, int value)
    {
        while (true)
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            if ((value == 0 && (next & 0x40) == 0) || (value == -1 && (next & 0x40) != 0))
            {
                output.Add(next);
                return;
            }
            output.Add((byte)(next | 0x80));
        }
    }
}

// A last compile that cannot answer, or whose kept data is damaged, declines the cutoff; any
// other failure is the compile's.
public sealed class DecliningEarlyCutoffEmitterTests
{
    private static readonly EarlyCutoffRequest Request = new(null!, null!, null!, null!);

    [Fact]
    public void TheCutoffsEmissionIsPassedOn()
    {
        var emission = new EarlyCutoffEmission([1], 1, "early cutoff: patched 1 of the last compile's functions\n");
        var inner = new Throwing(null, emission);

        Assert.Same(emission, new DecliningEarlyCutoffEmitter(inner).Emit(Request));
        Assert.Same(Request, inner.Asked);
    }

    [Fact]
    public void AnAnswerTheLastCompileLacksDeclines() =>
        Assert.Equal("early cutoff: declined (the last compile does not answer: no layout)\n",
            new DecliningEarlyCutoffEmitter(new Throwing(new UnitReplayMissException("no layout"), null)).Emit(Request).Account);

    [Fact]
    public void DamagedKeptDataDeclines()
    {
        var declined = new DecliningEarlyCutoffEmitter(new Throwing(new InvalidDataException("A unit record is corrupt."), null))
            .Emit(Request);

        Assert.Null(declined.Module);
        Assert.Equal("early cutoff: declined (the kept compile is damaged: A unit record is corrupt.)\n", declined.Account);
    }

    [Fact]
    public void AnyOtherFailureIsTheCompiles()
    {
        var failure = new InvalidOperationException("broken");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            new DecliningEarlyCutoffEmitter(new Throwing(failure, null)).Emit(Request)));
        Assert.Throws<ArgumentNullException>(() => new DecliningEarlyCutoffEmitter(null!));
    }

    private sealed class Throwing(Exception? failure, EarlyCutoffEmission? emission) : IEarlyCutoffEmitter
    {
        public EarlyCutoffRequest? Asked { get; private set; }

        public EarlyCutoffEmission Emit(EarlyCutoffRequest request)
        {
            Asked = request;
            return failure is null ? emission! : throw failure;
        }
    }
}
