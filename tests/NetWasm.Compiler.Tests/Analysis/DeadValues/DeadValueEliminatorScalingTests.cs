// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

// The eliminator costs what its method's instructions do, on the shapes that would make a marker quadratic: one local
// stored and loaded many times (each live load once walked all of the local's stores), and many stores nothing reads,
// which all go. Four times the shape is four times the work, not sixteen. The work is counted, not timed, so a busy
// machine cannot change it: the slots read from instructions, the liveness questions asked, and the bytes allocated.
public sealed class DeadValueEliminatorScalingTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private static readonly Dictionary<string, (Func<int, CilMethodBody> Make, int Size, bool Removes)> Shapes = new()
    {
        ["stores each next load reads"] = (count => Body(count, CilOperation.LoadLocal, 0), 1_000, false),
        ["stores nothing reads"] = (count => Body(count, CilOperation.LoadArgument, 1), 1_000, true),
    };

    public static TheoryData<string> Cases() => [.. Shapes.Keys];

    [Theory]
    [MemberData(nameof(Cases))]
    public void WorkGrowsWithTheShape(string shape)
    {
        var (make, size, removes) = Shapes[shape];
        Measure(make(2), removes);
        var small = Measure(make(size), removes);
        var large = Measure(make(4 * size), removes);

        Assert.True(small.Steps > size, $"{shape}: {small.Steps} steps counted for {size} statements");
        Assert.True(large.Steps < small.Steps * 5, $"{shape}: {size}: {small.Steps} steps; {4 * size}: {large.Steps}");
        Assert.True(large.Bytes < small.Bytes * 6, $"{shape}: {size}: {small.Bytes} bytes; {4 * size}: {large.Bytes}");
    }

    private static (long Steps, long Bytes) Measure(CilMethodBody body, bool removes)
    {
        var steps = new StepCounter();
        var eliminator = Eliminator(steps);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = eliminator.Rewrite(body);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(removes, !ReferenceEquals(body, result));
        return (steps.Count, bytes);
    }

    // count times `local = <read> + 1`, reading local 0 or argument 0, then return local 0.
    private static CilMethodBody Body(int count, CilOperation read, int stored)
    {
        var code = new CilBuilder();
        for (var statement = 0; statement < count; statement++)
        {
            code.Local(read, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, stored);
        }
        code.Local(CilOperation.LoadLocal, 0).Return();
        var owner = new EntityKey(Assembly, 0x02000001);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), owner, "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, [CliValueKind.I4]), 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.I4], code.Build()) { LocalSignatureTypes = [Int32, Int32] };
    }

    private static DeadValueEliminator Eliminator(StepCounter steps)
    {
        var slots = new CountingSlotReader(steps);
        var program = new Program();
        var validator = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var marker = new LiveInstructionMarker(new InstructionEffectClassifierFactory(
            new InstructionEffectClassifier(program, new PureMathCallClassifier(), NoVersionMarks.Instance, new IntegerConstantReader()), new DirectCallReader(),
            ObjectNullCheckEliminatorFactory.Planner(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), program, program)),
            slots, new CountingLivenessAnalyzer(new CilSlotLivenessAnalyzer(slots), steps));
        return new(new ControlFlowGraphBuilderFactory().Create(), validator, new StackValueOriginAnalysis(), marker, true);
    }

    private sealed class StepCounter
    {
        public long Count { get; set; }
    }

    private sealed class CountingSlotReader(StepCounter steps) : ISlotAccessReader
    {
        private readonly SlotAccessReader _reader = new();

        public SlotAccess? Read(CilInstruction instruction)
        {
            steps.Count++;
            return _reader.Read(instruction);
        }
    }

    // Counts each question whether a slot is live, which starts by looking up where the slot is live.
    private sealed class CountingLivenessAnalyzer(ICilSlotLivenessAnalyzer analyzer, StepCounter steps) : ICilSlotLivenessAnalyzer
    {
        public CilSlotLiveness Analyze(
            ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, IEnumerable<Slot> slots)
        {
            var liveness = analyzer.Analyze(instructions, indices, slots);
            return liveness with { LiveOut = new CountingMap(liveness.LiveOut, steps) };
        }
    }

    private sealed class CountingMap(IReadOnlyDictionary<Slot, HashSet<int>> map, StepCounter steps) : IReadOnlyDictionary<Slot, HashSet<int>>
    {
        public HashSet<int> this[Slot key]
        {
            get
            {
                steps.Count++;
                return map[key];
            }
        }

        public IEnumerable<Slot> Keys => map.Keys;

        public IEnumerable<HashSet<int>> Values => map.Values;

        public int Count => map.Count;

        public bool ContainsKey(Slot key) => map.ContainsKey(key);

        public bool TryGetValue(Slot key, [MaybeNullWhen(false)] out HashSet<int> value)
        {
            steps.Count++;
            return map.TryGetValue(key, out value);
        }

        public IEnumerator<KeyValuePair<Slot, HashSet<int>>> GetEnumerator() => map.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository, IRuntimeIntrinsicRegistry, ICalledMethodResolver
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new KeyNotFoundException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new KeyNotFoundException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new KeyNotFoundException();

        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
