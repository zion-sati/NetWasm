// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The three loop hoisters cost what their method's instructions do, on each shape that once made one of them
// quadratic: statements side by side, each a forward jump that is no loop (the expression and call hoisters scanned
// from each jump to the method's end); a deep nest of loops (each loop walked all of its inner ones); a loop whose
// test reads many values (each read walked the test before it, for the jumps that land there and for what may change
// the value); pure calls nested in one another (each call walked the calls in its arguments, and each division walked
// the quotients under it to learn its operands' kind); and long runs no expression comes from, with no branch or failing before their branch (the expression hoister read such a run
// again from each of its instructions). Sixteen times the shape takes up to some 26 times as long, the larger body missing
// the caches more, and would take 256 times as long if a hoister were quadratic.
//
// It runs alone: tests beside it would charge their time to one size and not the other.
[Collection(nameof(HoisterTimings))]
public sealed class LoopInvariantHoisterScalingTests(ITestOutputHelper output)
{
    // The limit lies as far below a quadratic hoister's time as above the slowest linear one's.
    private const int Growth = 16;
    private const int Limit = 80;

    private static readonly CliTypeIdentity Float64 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly MethodInstanceModel Sqrt = SqrtMethod();
    private static readonly CilOperand Field = new CilOperand.Entity(Fields.Key);

    public static TheoryData<string, string> Cases()
    {
        var cases = new TheoryData<string, string>();
        foreach (var shape in Shapes.Keys)
        {
            foreach (var hoister in Hoisters.Keys) cases.Add(shape, hoister);
        }
        return cases;
    }

    [Theory]
    [Trait("Category", "Performance")]
    [MemberData(nameof(Cases))]
    public void TimeGrowsWithTheShape(string shape, string hoister)
    {
        var (make, size) = Shapes[shape];
        var rewrite = Hoisters[hoister];
        var small = make(size);
        var large = make(Growth * size);
        rewrite(large);
        // The sizes take turns, each after a collection, and each keeps its best time, so neither pays for the other's
        // garbage or for a busy moment of the host.
        var (smallTicks, largeTicks) = (long.MaxValue, long.MaxValue);
        for (var round = 0; round < 5; round++)
        {
            smallTicks = Math.Min(smallTicks, Time(rewrite, small));
            largeTicks = Math.Min(largeTicks, Time(rewrite, large));
        }
        output.WriteLine($"{shape}, {hoister}: {(double)largeTicks / smallTicks:F1} times as long");
        Assert.True(largeTicks < smallTicks * Limit, $"{shape}, {hoister}: {size}: {smallTicks} ticks; {Growth * size}: {largeTicks}");
    }

    // The shapes of calls are CoreLib's Math.Sqrt, a call the hoisters may move only because the classifier finds it
    // pure: a program's own Math is no pure call, and nothing would be hoisted or walked to time.
    [Fact]
    public void TheCallsAreOnesTheHoistersMove() => Assert.True(new PureMathCallClassifier().IsPure(Sqrt));

    // The walk to a moved read goes on over the reads moved before it, so the shape must move them all.
    [Fact]
    public void EveryReadOfTheMovedTestReadsMoves()
    {
        var instructions = Hoisters["read"](Shapes["moved test reads"].Make(8)).Instructions;
        var jump = instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.Branch);
        // The same read moves once, and each place that read it reads its local.
        Assert.Single(instructions.Take(jump), static instruction => instruction.Operation == CilOperation.LoadStaticField);
        Assert.DoesNotContain(instructions.Skip(jump), static instruction => instruction.Operation == CilOperation.LoadStaticField);
    }

    private static readonly Dictionary<string, (Func<int, CilMethodBody> Make, int Size)> Shapes = new()
    {
        ["statements"] = (IfElses, 4_000),
        ["nest"] = (Nest, 500),
        ["test reads"] = (count => TestReads(count, new(CilOperation.Pop, new CilOperand.None())), 4_000),
        ["moved test reads"] = (count => TestReads(count, new(CilOperation.StoreLocal, new CilOperand.Index(1))), 4_000),
        ["sum"] = (Sum, 2_500),
        ["nested calls"] = (NestedCalls, 2_000),
        ["inner call of an outer move"] = (InnerCallOfAnOuterMove, 2_000),
        ["quotients"] = (Quotients, 2_000),
        ["sum before a branch"] = (SumBeforeABranch, 2_000),
    };

    private static readonly Dictionary<string, Func<CilMethodBody, CilMethodBody>> Hoisters = CreateHoisters();

    private static Dictionary<string, Func<CilMethodBody, CilMethodBody>> CreateHoisters()
    {
        var fields = new Fields();
        var read = new LoopInvariantReadHoister(new FieldLoadEffectsFactory(new Calls(), new PureMathCallClassifier(), NoVersionMarks.Instance, fields, new FieldStorageClassifier(), FieldStoreFixtures.Places(new NoTypes(), fields), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder()),
            new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), new HandlerInstructionFinder(), new SkippableLoopInstructionFinder(new LoopExitFinder()),
            new LoopReadEffectSummarizer(new LoopExitFinder()),
            new InvariantReadRunFinder(new InvariantRunReader(FieldStoreFixtures.Containers(new NoTypes(), fields), new FieldStorageClassifier(), fields, new NoTypes()),
                new BlockEndStackEffectResolver(new StackEffectResolver(new Calls()))),
            new HoistableReadSelector(new AnticipatedReadProver(), new LoopEntryProver(new IntegerComparisonOperationDecider(), new SlotDeclaredTypeReader(new ArgumentTypeReader())), fields), new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder(), NoEntryObjects.Instance, true);
        var expression = LoopInvariantExpressionHoisterFactory.Create(new Calls(), new NoIntrinsics(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
            new RoslynLoopFinder(), new HandlerInstructionFinder(), new SkippableLoopInstructionFinder(new LoopExitFinder()), new WrittenSlotFinder(), true);
        var call = LoopInvariantCallHoisterFactory.Create(new Calls(), new PureMathCallClassifier(), new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), new WrittenSlotFinder(), true);
        return new() { ["read"] = read.Rewrite, ["expression"] = expression.Rewrite, ["call"] = call.Rewrite };
    }

    private static long Time(Func<CilMethodBody, CilMethodBody> rewrite, CilMethodBody body)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var stopwatch = Stopwatch.StartNew();
        rewrite(body);
        return stopwatch.ElapsedTicks;
    }

    // A pure call first, so the call hoister looks at the method, then count `if (S) nop else nop`, then ret.
    private static CilMethodBody IfElses(int count)
    {
        var code = Prefix();
        for (var statement = 0; statement < count; statement++)
        {
            var start = code.Count;
            code.Add((CilOperation.LoadStaticField, Field));
            code.Add((CilOperation.BranchIfFalse, new CilOperand.BranchTarget(start + 4)));
            code.Add((CilOperation.Nop, new CilOperand.None()));
            code.Add((CilOperation.Branch, new CilOperand.BranchTarget(start + 5)));
            code.Add((CilOperation.Nop, new CilOperand.None()));
        }
        code.Add((CilOperation.Return, new CilOperand.None()));
        return Body("IfElses", code);
    }

    // depth loops, each nested in the one before, each testing S: br test; (inner loops); test: ldsfld S; brtrue body.
    private static CilMethodBody Nest(int depth)
    {
        var code = Prefix();
        var origin = code.Count;
        for (var level = 0; level < depth; level++)
        {
            code.Add((CilOperation.Branch, new CilOperand.BranchTarget(origin + depth + 1 + (depth - 1 - level) * 2)));
        }
        code.Add((CilOperation.Nop, new CilOperand.None()));
        for (var level = depth - 1; level >= 0; level--)
        {
            code.Add((CilOperation.LoadStaticField, Field));
            code.Add((CilOperation.BranchIfTrue, new CilOperand.BranchTarget(origin + level + 1)));
        }
        code.Add((CilOperation.Return, new CilOperand.None()));
        return Body("Nest", code);
    }

    // One loop whose test reads S count times before the read it branches on, and takes each value off the stack: a pop
    // keeps the reads after it in the loop, and a store lets every read move.
    private static CilMethodBody TestReads(int count, (CilOperation, CilOperand) take)
    {
        var code = Prefix();
        var jump = code.Count;
        code.Add((CilOperation.Branch, new CilOperand.BranchTarget(jump + 2)));
        code.Add((CilOperation.Nop, new CilOperand.None()));
        for (var read = 0; read < count; read++)
        {
            code.Add((CilOperation.LoadStaticField, Field));
            code.Add(take);
        }
        code.Add((CilOperation.LoadStaticField, Field));
        code.Add((CilOperation.BranchIfTrue, new CilOperand.BranchTarget(jump + 1)));
        code.Add((CilOperation.Return, new CilOperand.None()));
        return Body("TestReads", code);
    }

    // One loop whose body sums count + 1 reads of a local it never writes, then drops the sum.
    private static CilMethodBody Sum(int count)
    {
        var body = new List<(CilOperation, CilOperand)> { (CilOperation.LoadLocal, new CilOperand.Index(0)) };
        for (var term = 0; term < count; term++)
        {
            body.Add((CilOperation.LoadLocal, new CilOperand.Index(0)));
            body.Add((CilOperation.Add, new CilOperand.None()));
        }
        body.Add((CilOperation.Pop, new CilOperand.None()));
        return Loop("Sum", body);
    }

    // One loop whose body takes the square root of a local's count times over, then drops it.
    private static CilMethodBody NestedCalls(int count)
    {
        var body = new List<(CilOperation, CilOperand)> { (CilOperation.LoadLocal, new CilOperand.Index(0)) };
        for (var call = 0; call < count; call++) body.Add((CilOperation.Call, new CilOperand.MethodInstance(Sqrt)));
        body.Add((CilOperation.Pop, new CilOperand.None()));
        return Loop("NestedCalls", body);
    }

    // An inner loop takes the square root of a local's count times over, adds a local the outer loop writes and takes the
    // root of the sum: the outer loop moves the chain, and the inner loop's last call walks back over it once.
    private static CilMethodBody InnerCallOfAnOuterMove(int count)
    {
        var code = Prefix();
        var outerJump = code.Count;
        var inner = new List<(CilOperation, CilOperand)> { (CilOperation.LoadLocal, new CilOperand.Index(0)) };
        for (var call = 0; call < count; call++) inner.Add((CilOperation.Call, new CilOperand.MethodInstance(Sqrt)));
        inner.Add((CilOperation.LoadLocal, new CilOperand.Index(1)));
        inner.Add((CilOperation.Add, new CilOperand.None()));
        inner.Add((CilOperation.Call, new CilOperand.MethodInstance(Sqrt)));
        inner.Add((CilOperation.Pop, new CilOperand.None()));
        // The outer body: the inner loop (its jump, body and two-instruction test), then ldloc.0; stloc.1.
        var outerTest = outerJump + 1 + 1 + inner.Count + 2 + 2;
        code.Add((CilOperation.Branch, new CilOperand.BranchTarget(outerTest)));
        var innerJump = code.Count;
        code.Add((CilOperation.Branch, new CilOperand.BranchTarget(innerJump + 1 + inner.Count)));
        code.AddRange(inner);
        code.Add((CilOperation.LoadStaticField, Field));
        code.Add((CilOperation.BranchIfTrue, new CilOperand.BranchTarget(innerJump + 1)));
        code.Add((CilOperation.LoadLocal, new CilOperand.Index(0)));
        code.Add((CilOperation.StoreLocal, new CilOperand.Index(1)));
        code.Add((CilOperation.LoadStaticField, Field));
        code.Add((CilOperation.BranchIfTrue, new CilOperand.BranchTarget(outerJump + 1)));
        code.Add((CilOperation.Return, new CilOperand.None()));
        return Body("InnerCallOfAnOuterMove", code);
    }

    // A pure call of a1 / (a2 / (... / an)) in a loop: the loads, then the divisions, then the call.
    private static CilMethodBody Quotients(int count)
    {
        var body = new List<(CilOperation, CilOperand)>();
        for (var term = 0; term < count; term++) body.Add((CilOperation.LoadLocal, new CilOperand.Index(0)));
        for (var term = 1; term < count; term++) body.Add((CilOperation.Divide, new CilOperand.None()));
        body.Add((CilOperation.Call, new CilOperand.MethodInstance(Sqrt)));
        body.Add((CilOperation.Pop, new CilOperand.None()));
        return Loop("Quotients", body);
    }

    // A sum a1 + (a2 + (... + an)) in a loop, dropped, then a forward branch: a run from any load but the first fails at
    // an addition with one value left, before the branch it would need.
    private static CilMethodBody SumBeforeABranch(int count)
    {
        var body = new List<(CilOperation, CilOperand)>();
        for (var term = 0; term < count; term++) body.Add((CilOperation.LoadLocal, new CilOperand.Index(0)));
        for (var term = 1; term < count; term++) body.Add((CilOperation.Add, new CilOperand.None()));
        body.Add((CilOperation.Pop, new CilOperand.None()));
        body.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(1)));
        // Past the prefix and the entry jump, to the nop after the branch.
        body.Add((CilOperation.BranchIfTrue, new CilOperand.BranchTarget(Prefix().Count + 1 + body.Count + 1)));
        body.Add((CilOperation.Nop, new CilOperand.None()));
        return Loop("SumBeforeABranch", body);
    }

    private static CilMethodBody Loop(string name, List<(CilOperation, CilOperand)> body)
    {
        var code = Prefix();
        var jump = code.Count;
        code.Add((CilOperation.Branch, new CilOperand.BranchTarget(jump + 1 + body.Count)));
        code.AddRange(body);
        code.Add((CilOperation.LoadStaticField, Field));
        code.Add((CilOperation.BranchIfTrue, new CilOperand.BranchTarget(jump + 1)));
        code.Add((CilOperation.Return, new CilOperand.None()));
        return Body(name, code);
    }

    private static List<(CilOperation, CilOperand)> Prefix() =>
    [
        (CilOperation.LoadLocal, new CilOperand.Index(0)),
        (CilOperation.Call, new CilOperand.MethodInstance(Sqrt)),
        (CilOperation.Pop, new CilOperand.None()),
    ];

    private static CilMethodBody Body(string name, List<(CilOperation, CilOperand)> code) => new(
        new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
            name, true, MethodSignatureModel.Create(CliValueKind.Void), 0),
        8, [CliValueKind.F8, CliValueKind.F8],
        [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Item1, instruction.Item2))]);

    private static MethodInstanceModel SqrtMethod()
    {
        var signature = MethodSignatureModel.Create(Float64, Float64);
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000002),
            new(ValidationTestData.Assembly, 0x02000003), "Sqrt", true, signature, 1);
        return new(definition, CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System", "Math", isValueType: false), [],
            signature);
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    private sealed class NoTypes : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new KeyNotFoundException();
    }

    private sealed class Fields : IFieldRepository
    {
        public static readonly EntityKey Key = new(ValidationTestData.Assembly, 0x04000001);

        public FieldDefinitionModel GetField(EntityKey key) =>
            key == Key ? new(key, new(ValidationTestData.Assembly, 0x02000002), "S", CliValueKind.I4, true) : throw new KeyNotFoundException();
    }
}

[CollectionDefinition(nameof(HoisterTimings), DisableParallelization = true)]
public sealed class HoisterTimings;
