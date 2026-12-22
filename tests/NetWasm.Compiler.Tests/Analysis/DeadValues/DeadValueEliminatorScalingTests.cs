// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

// The eliminator costs what its method's instructions do, on the shapes that would make a marker quadratic: one local
// stored and loaded many times (each live load once walked all of the local's stores), and many stores nothing reads,
// which all go. Four times the shape takes about four times as long, not sixteen.
//
// It runs alone: tests beside it would charge their time to one size and not the other.
[Collection(nameof(DeadValueTimings))]
public sealed class DeadValueEliminatorScalingTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private static readonly Dictionary<string, (Func<int, CilMethodBody> Make, int Size, bool Removes)> Shapes = new()
    {
        ["stores each next load reads"] = (count => Body(count, CilOperation.LoadLocal, 0), 5_000, false),
        ["stores nothing reads"] = (count => Body(count, CilOperation.LoadArgument, 1), 5_000, true),
    };

    public static TheoryData<string> Cases() => [.. Shapes.Keys];

    [Theory]
    [Trait("Category", "Performance")]
    [MemberData(nameof(Cases))]
    public void TimeGrowsWithTheShape(string shape)
    {
        var (make, size, removes) = Shapes[shape];
        var eliminator = Eliminator();
        var small = make(size);
        var large = make(4 * size);
        Assert.Equal(removes, !ReferenceEquals(large, eliminator.Rewrite(large)));
        // The sizes take turns, each after a collection, and each keeps its best time, so neither pays for the other's
        // garbage or for a busy moment of the host.
        var (smallTicks, largeTicks) = (long.MaxValue, long.MaxValue);
        for (var round = 0; round < 5; round++)
        {
            smallTicks = System.Math.Min(smallTicks, Time(eliminator, small));
            largeTicks = System.Math.Min(largeTicks, Time(eliminator, large));
        }
        Assert.True(largeTicks < smallTicks * 8, $"{shape}: {size}: {smallTicks} ticks; {4 * size}: {largeTicks}");
    }

    private static long Time(DeadValueEliminator eliminator, CilMethodBody body)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var stopwatch = Stopwatch.StartNew();
        eliminator.Rewrite(body);
        return stopwatch.ElapsedTicks;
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

    private static DeadValueEliminator Eliminator()
    {
        var program = new Program();
        var validator = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var marker = new LiveInstructionMarker(new InstructionEffectClassifierFactory(
            new InstructionEffectClassifier(program, new PureMathCallClassifier(), NoVersionMarks.Instance, new IntegerConstantReader()), new DirectCallReader(),
            ObjectNullCheckEliminatorFactory.Planner(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), program, program)),
            new SlotAccessReader(), new CilSlotLivenessAnalyzer(new SlotAccessReader()));
        return new(new ControlFlowGraphBuilderFactory().Create(), validator, new StackValueOriginAnalysis(), marker, true);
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

[CollectionDefinition(nameof(DeadValueTimings), DisableParallelization = true)]
public sealed class DeadValueTimings;
