// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A pure Math call made again on the same arguments takes the first call's
// result when nothing between the two changes what they read and no jump lands
// between them. The near misses keep both calls.
public sealed class PureCallReuserTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly CliTypeIdentity Float64 = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly MethodInstanceModel Sin = Method("System", "Math", "Sin", 0x06000002);
    private static readonly MethodInstanceModel Cos = Method("System", "Math", "Cos", 0x06000003);
    private static readonly MethodInstanceModel Sqrt = Method("System", "Math", "Sqrt", 0x06000004);
    private static readonly MethodInstanceModel SinF = Method("System", "MathF", "Sin", 0x06000006, single: true);
    private static readonly MethodInstanceModel Other = Method("Fixture", "Effects", "Next", 0x06000005);
    private static readonly CilOperand.FieldInstance Field = new(new(
        new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "x", CliValueKind.F8, IsStatic: true),
        CliTypeIdentity.Named(Assembly, "Fixture", "Statics", isValueType: false), Float64));

    public static TheoryData<string, int> Shapes() => new()
    {
        // The shape and how many calls the rewrite leaves.
        { "argument", 1 },
        { "static field", 1 },
        { "arithmetic", 1 },
        { "three times", 1 },
        { "nested", 2 },
        { "other local stored between", 1 },
        { "branch away between", 1 },
        { "different arguments", 2 },
        { "different method", 2 },
        { "local stored between", 2 },
        { "argument stored between", 2 },
        { "static field stored between", 2 },
        { "other call between", 3 },
        { "jump lands between", 2 },
        { "address taken", 2 },
        { "integer arithmetic", 2 },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ReusesOnlyRepeatsWithUnchangedArguments(string shape, int calls)
    {
        var body = Shape(shape);

        var depths = new RecordingDepths();
        var rewritten = new PureCallReuser(new OperandCalledMethodResolver(), new PureMathCallClassifier(), depths, Effects(), new AddressTakenVariableFinder(), enabled: true).Rewrite(body);

        Assert.Equal(calls, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.Call));
        Assert.Equal(calls == Calls(body), ReferenceEquals(body, rewritten));
        // A rewritten body's maximum stack is fitted, as its dup can reach past it; an unchanged one is not.
        Assert.Equal(ReferenceEquals(body, rewritten) ? 0 : 1, depths.Fitted);
        if (!ReferenceEquals(body, rewritten))
        {
            var local = Assert.Single(rewritten.Locals.Skip(body.Locals.Length));
            Assert.Equal(CliValueKind.F8, local);
            Assert.Contains(rewritten.Instructions, static instruction => instruction.Operation == CilOperation.Duplicate);
        }
        Assert.Same(body, new PureCallReuser(new OperandCalledMethodResolver(), new PureMathCallClassifier(), depths, Effects(), new AddressTakenVariableFinder(), enabled: false).Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => new PureCallReuser(new OperandCalledMethodResolver(), new PureMathCallClassifier(), null!, Effects(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new PureCallReuser(new OperandCalledMethodResolver(), null!, depths, Effects(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new PureCallReuser(new OperandCalledMethodResolver(), new PureMathCallClassifier(), depths, null!, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new PureCallReuser(null!, new PureMathCallClassifier(), depths, Effects(), new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new PureCallReuser(new OperandCalledMethodResolver(), new PureMathCallClassifier(), depths, Effects(), null!, true));
    }

    // Every instruction that only computes a value is part of a repeated call's arguments.
    public static TheoryData<string> Computations() => new()
    {
        "constant int64", "constant float32", "constant float64", "subtract", "multiply", "negate", "to float32", "to float64",
    };

    [Theory]
    [MemberData(nameof(Computations))]
    public void ARepeatOfAComputedArgumentIsReused(string computation)
    {
        CilInstruction[] argument = computation switch
        {
            "constant int64" => [I(CilOperation.LoadInt64)],
            "constant float32" => [I(CilOperation.LoadFloat32)],
            "constant float64" => [I(CilOperation.LoadFloat64)],
            "subtract" => [Arg(0), Arg(1), I(CilOperation.Subtract)],
            "multiply" => [Arg(0), Arg(1), I(CilOperation.Multiply)],
            "negate" => [Arg(0), I(CilOperation.Negate)],
            "to float32" => [Arg(0), I(CilOperation.ConvertFloat32)],
            _ => [Arg(0), I(CilOperation.ConvertFloat64)],
        };
        var body = Body([.. argument, Call(Sin), .. argument, Call(Sin), I(CilOperation.Multiply)]);

        var rewritten = Reuser().Rewrite(body);

        Assert.Equal(1, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.Call));
    }

    // An argument that is a call with effects is no value to reuse, however alike the two calls look.
    [Fact]
    public void AnArgumentThatIsAnImpureCallEndsTheWalk()
    {
        var body = Body([Arg(0), Call(Other), Call(Sin), Arg(0), Call(Other), Call(Sin), I(CilOperation.Multiply)]);

        Assert.Same(body, Reuser().Rewrite(body));
    }

    // A call that names no method is no value the walk can vouch for.
    [Fact]
    public void AnArgumentThatIsAnUnresolvedCallEndsTheWalk()
    {
        var body = Body([Arg(0), I(CilOperation.Call), Call(Sin), Arg(0), I(CilOperation.Call), Call(Sin), I(CilOperation.Multiply)]);

        Assert.Same(body, Reuser().Rewrite(body));
    }

    // A single precision call keeps its value in a single precision local.
    [Fact]
    public void ASinglePrecisionRepeatKeepsASinglePrecisionLocal()
    {
        var body = Body([Arg(0), Call(SinF), Arg(0), Call(SinF), I(CilOperation.Multiply)]);

        var rewritten = Reuser().Rewrite(body);

        Assert.Equal(1, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.Call));
        Assert.Equal(CliValueKind.F4, Assert.Single(rewritten.Locals.Skip(body.Locals.Length)));
        Assert.Equal(CliValueKind.F4, Assert.Single(rewritten.LocalSignatureTypes.Skip(body.LocalSignatureTypes.Length)).StackKind);
    }

    // A handler or a filter is entered from elsewhere, as a jump lands: a call before it is not the call after it.
    [Theory]
    [InlineData(2, -1, -1)]
    [InlineData(-1, 2, -1)]
    [InlineData(-1, -1, 2)]
    public void ARegionsEntryBetweenTheCallsKeepsBoth(int tryOffset, int handlerOffset, int filterOffset)
    {
        var body = Shape("argument");
        body = body with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, tryOffset < 0 ? 0 : tryOffset, 1, handlerOffset < 0 ? 3 : handlerOffset, 1,
                    null, filterOffset < 0 ? null : filterOffset),
            ],
        };

        Assert.Same(body, Reuser().Rewrite(body));
    }

    // The same length and the same operands are not enough: a local is no argument of that index.
    [Fact]
    public void ALocalAndAnArgumentOfOneIndexAreNotTheSameValue()
    {
        var body = Body([Arg(0), Call(Sin), Local(0), Call(Sin), I(CilOperation.Multiply)]);

        Assert.Same(body, Reuser().Rewrite(body));
    }

    private static PureCallReuser Reuser() =>
        new(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new RecordingDepths(), Effects(), new AddressTakenVariableFinder(), enabled: true);

    // An instruction whose stack effect is unknown ends the walk back from a call, so no window is read and nothing is
    // reused.
    [Fact]
    public void AnInstructionWithoutAStackEffectLeavesTheBodyAlone()
    {
        var body = Shape("argument");

        Assert.Same(body, new PureCallReuser(new OperandCalledMethodResolver(), new PureMathCallClassifier(), new RecordingDepths(),
            new NoEffects(), new AddressTakenVariableFinder(), enabled: true).Rewrite(body));
    }

    private static StackEffectResolver Effects() => new(new OperandCalledMethodResolver());

    private sealed class NoEffects : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) => null;
    }

    private sealed class RecordingDepths : IStackDepthFitter
    {
        public int Fitted { get; private set; }

        public CilMethodBody Fit(CilMethodBody body)
        {
            Fitted++;
            return body;
        }
    }

    private static int Calls(CilMethodBody body) =>
        body.Instructions.Count(static instruction => instruction.Operation == CilOperation.Call);

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "argument" => Body([Arg(0), Call(Sin), Arg(0), Call(Sin), I(CilOperation.Multiply)]),
        "static field" => Body([Static(), Call(Sin), Static(), Call(Sin), I(CilOperation.Multiply)]),
        "arithmetic" => Body([Arg(0), Arg(1), I(CilOperation.Divide), Call(Sin), Arg(0), Arg(1), I(CilOperation.Divide), Call(Sin),
            I(CilOperation.Add)]),
        "three times" => Body([Arg(0), Call(Sin), Arg(0), Call(Sin), I(CilOperation.Multiply), Arg(0), Call(Sin), I(CilOperation.Add)]),
        "nested" => Body([Arg(0), Call(Sin), Call(Sqrt), Arg(0), Call(Sin), Call(Sqrt), I(CilOperation.Add)]),
        "other local stored between" => Body([Arg(0), Call(Sin), Arg(1), I(CilOperation.StoreLocal, new CilOperand.Index(1)),
            Arg(0), Call(Sin), I(CilOperation.Multiply)]),
        "branch away between" => Body([Arg(0), Call(Sin), Arg(1), I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(-1)),
            Arg(0), Call(Sin), I(CilOperation.Multiply)]),
        "different arguments" => Body([Arg(0), Call(Sin), Arg(1), Call(Sin), I(CilOperation.Multiply)]),
        "different method" => Body([Arg(0), Call(Sin), Arg(0), Call(Cos), I(CilOperation.Multiply)]),
        "local stored between" => Body([Local(1), Call(Sin), Arg(0), I(CilOperation.StoreLocal, new CilOperand.Index(1)),
            Local(1), Call(Sin), I(CilOperation.Multiply)]),
        "argument stored between" => Body([Arg(0), Call(Sin), Arg(1), I(CilOperation.StoreArgument, new CilOperand.Index(0)),
            Arg(0), Call(Sin), I(CilOperation.Multiply)]),
        "static field stored between" => Body([Static(), Call(Sin), Arg(1), I(CilOperation.StoreStaticField, Field),
            Static(), Call(Sin), I(CilOperation.Multiply)]),
        "other call between" => Body([Static(), Call(Sin), Call(Other), I(CilOperation.Pop), Static(), Call(Sin), I(CilOperation.Multiply)]),
        "jump lands between" => Body([Arg(0), Call(Sin), Arg(0), Call(Sin), I(CilOperation.Multiply)], jumpTo: 2),
        "address taken" => Body([Local(1), Call(Sin), Local(1), Call(Sin), I(CilOperation.Multiply),
            I(CilOperation.LoadLocalAddress, new CilOperand.Index(1)), I(CilOperation.Pop)]),
        _ => Body([I(CilOperation.LoadInt32, 7), Local(0), I(CilOperation.Remainder), I(CilOperation.ConvertFloat64), Call(Sin),
            I(CilOperation.LoadInt32, 7), Local(0), I(CilOperation.Remainder), I(CilOperation.ConvertFloat64), Call(Sin),
            I(CilOperation.Multiply)]),
    };

    // The code, its value popped, then a return; a branch target of -1 is the
    // return, and jumpTo makes a jump at the start land on that instruction.
    private static CilMethodBody Body(CilInstruction[] code, int? jumpTo = null)
    {
        var all = new List<CilInstruction>();
        if (jumpTo is not null) all.Add(I(CilOperation.Branch));
        var start = all.Count;
        all.AddRange(code);
        all.Add(I(CilOperation.Pop));
        all.Add(I(CilOperation.Return));
        var end = all.Count - 1;
        if (jumpTo is { } target) all[0] = all[0] with { Operand = new CilOperand.BranchTarget(start + target) };
        var instructions = all.Select((instruction, index) => instruction with
        {
            Offset = index,
            NextOffset = index + 1,
            Operand = instruction.Operand is CilOperand.BranchTarget { Offset: -1 } ? new CilOperand.BranchTarget(end) : instruction.Operand,
        }).ToImmutableArray();
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), Float64, Float64);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        return new(method, 6, [CliValueKind.I4, CliValueKind.F8], instructions)
        {
            LocalSignatureTypes = [CliTypeIdentity.Primitive("i4", CliValueKind.I4), Float64],
        };
    }

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    private static CilInstruction I(CilOperation operation, int value) => I(operation, new CilOperand.ConstantI4(value));

    private static CilInstruction Arg(int index) => I(CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Local(int index) => I(CilOperation.LoadLocal, new CilOperand.Index(index));

    private static CilInstruction Static() => I(CilOperation.LoadStaticField, Field);

    private static CilInstruction Call(MethodInstanceModel method) => I(CilOperation.Call, new CilOperand.MethodInstance(method));

    private static MethodInstanceModel Method(string ns, string type, string name, int token, bool single = false)
    {
        var precision = single ? CliTypeIdentity.Primitive("f4", CliValueKind.F4) : Float64;
        var signature = MethodSignatureModel.Create(precision, precision);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, true, signature, 1);
        // System's types are CoreLib's, as in a program.
        return new(definition, CliTypeIdentity.Named(ns == "System" ? CoreLib : Assembly, ns, type, isValueType: false), [], signature);
    }

    private sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}
