// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ConstantArgumentSpecializerTests
{
    private static readonly HashSet<ScalarConstant>?[] Inputs = [Set(7), [new ScalarConstant.Null()], Set(1, 2)];

    // ldarg.0; ldarg.1; ldarg.2; ldarg.0; ldfld-like pop site; ret
    private static readonly ManagedMethodBody Body = Bodied(
        Static(1, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4),
        At(0, CilOperation.LoadArgument, 0), At(1, CilOperation.LoadArgument, 1), At(2, CilOperation.LoadArgument, 2),
        Instruction(3, CilOperation.Pop), Instruction(4, CilOperation.Pop), Instruction(5, CilOperation.Return));

    private static ConstantSpecialization? Specialize(Steps steps, HashSet<ScalarConstant>?[]? inputs = null,
        ManagedMethodBody? body = null)
    {
        var specializer = new ConstantArgumentSpecializer(steps, steps, steps, steps, steps, steps, steps, steps);
        return specializer.Specialize(body ?? Body, inputs ?? Inputs);
    }

    [Fact]
    public void ReplacesTheLoadsOfTheParametersEveryCallerPassesAsOneConstant()
    {
        var steps = new Steps();

        var specialized = Specialize(steps)!;

        var instructions = specialized.Body.Instructions;
        Assert.Equal(new CilOperand.ConstantI4(7), instructions[0].Operand);
        Assert.Equal(CilOperation.LoadNull, instructions[1].Operation);
        Assert.Equal(CilOperation.LoadArgument, instructions[2].Operation);
        Assert.Equal(steps.ReliedSets, specialized.Relied);
        Assert.Same(steps.Written, specialized.Body);
    }

    [Fact]
    public void LeavesAConstantOfAnotherKindThanItsParameterAndAnswersNothing()
    {
        Assert.Null(Specialize(new Steps(), [[new ScalarConstant.Null()], Set(3), null]));
    }

    [Fact]
    public void ReadsAStoredParameterOnlyWhereTheLoadsBeforeItsStoresWereFound()
    {
        var steps = new Steps { Stored = [0], Entered = new([0], [Int(7), null, null]) };

        var instructions = Specialize(steps)!.Body.Instructions;

        Assert.Equal(new CilOperand.ConstantI4(7), instructions[0].Operand);
        Assert.Null(steps.SwitchValues![0]);
        Assert.Null(steps.NullTestKnown![0]);
    }

    [Fact]
    public void PutsEachStepsReplacementAtItsPosition()
    {
        var steps = new Steps
        {
            Spans = new() { [2] = Constant(2, 30) },
            Pruned = new() { [3] = Instruction(3, CilOperation.Nop) },
            Tested = new() { [4] = Instruction(4, CilOperation.Nop) },
        };

        var instructions = Specialize(steps, [null, null, null])!.Body.Instructions;

        Assert.Equal(new CilOperand.ConstantI4(30), instructions[2].Operand);
        Assert.Equal(CilOperation.Nop, instructions[3].Operation);
        Assert.Equal(CilOperation.Nop, instructions[4].Operation);
        Assert.Equal(CilOperation.LoadArgument, instructions[0].Operation);
    }

    // The reads of a default struct are found on their own, so a parameter the method stores to is still given to them.
    [Fact]
    public void PutsTheFieldOfADefaultStructInPlaceOfItsRead()
    {
        var steps = new Steps { Stored = [0], Structs = new() { [3] = Constant(3, 0) } };

        var instructions = Specialize(steps, [[new ScalarConstant.DefaultStruct()], null, null])!.Body.Instructions;

        Assert.Equal(new CilOperand.ConstantI4(0), instructions[3].Operand);
        Assert.Equal(new ScalarConstant.DefaultStruct(), steps.StructKnown![0]);
        Assert.Null(steps.NullTestKnown![0]);
        Assert.Equal(CilOperation.LoadArgument, instructions[0].Operation);
    }

    [Fact]
    public void SaysWhichArgumentsNoCallerPassesNull()
    {
        var specialized = Specialize(new Steps(), [null, [new ScalarConstant.NonNull()], null])!;

        Assert.Equal([1], specialized.Body.NonNullArguments);
    }

    [Fact]
    public void ReliesOnTheClassOfAnObjectOnlyWhereARewriteReadIt()
    {
        var made = new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
        var steps = new Steps
        {
            Types = new(new Dictionary<int, CilInstruction> { [3] = Instruction(3, CilOperation.Nop) }, new HashSet<int> { 1 }),
        };

        var specialized = Specialize(steps, [[made], [made], null])!;

        Assert.Equal(CilOperation.Nop, specialized.Body.Instructions[3].Operation);
        Assert.Equal([0, 1], specialized.Body.NonNullArguments.Order());
        Assert.Equal(new ScalarConstant.NonNull(), Assert.Single(specialized.Relied[0]!));
        Assert.Equal(made, Assert.Single(specialized.Relied[1]!));
        Assert.Null(specialized.Relied[2]);
    }

    [Fact]
    public void PutsTheLengthOfASpanInPlaceOfItsRead()
    {
        var steps = new Steps
        {
            Spans = new()
            {
                [2] = Instruction(2, CilOperation.Nop),
                [3] = Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            },
        };

        var instructions = Specialize(steps, [null, null, null])!.Body.Instructions;

        Assert.Equal(6, instructions.Length);
        Assert.Equal(CilOperation.Nop, instructions[2].Operation);
        Assert.Equal(new CilOperand.ConstantI4(5), instructions[3].Operand);
    }

    [Fact]
    public void RejectsMissingSteps()
    {
        var s = new Steps();
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(null!, s, s, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, null!, s, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, s, null!, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, s, s, null!, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, s, s, s, null!, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, s, s, s, s, null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, s, s, s, s, s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentSpecializer(s, s, s, s, s, s, s, null!));
    }

    private sealed class Steps : IReliedArgumentFinder, IStoredParameterLoadFinder, IParameterSwitchPruner,
        IParameterNullTestDecider, IParameterTypeReadFinder, ISpanLengthReadFinder, IDefaultStructReadFinder, IMethodSpecializer
    {
        public HashSet<int> Stored { get; init; } = [];
        public StoredParameterLoads Entered { get; init; } = new([], [null, null, null]);
        public Dictionary<int, CilInstruction> Pruned { get; init; } = [];
        public Dictionary<int, CilInstruction> Tested { get; init; } = [];
        public ParameterTypeReads Types { get; init; } = new(new Dictionary<int, CilInstruction>(), new HashSet<int>());
        public Dictionary<int, CilInstruction> Spans { get; init; } = [];
        public Dictionary<int, CilInstruction> Structs { get; init; } = [];
        public ScalarConstant?[]? StructKnown { get; private set; }
        public HashSet<ScalarConstant>?[]? ReliedSets { get; private set; }
        public HashSet<ScalarConstant>?[]? SwitchValues { get; private set; }
        public ScalarConstant?[]? NullTestKnown { get; private set; }
        public CilMethodBody? Written { get; private set; }

        ParameterTypeReads IParameterTypeReadFinder.Find(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known) => Types;

        ReliedArguments IReliedArgumentFinder.Find(ManagedMethodBody method, HashSet<ScalarConstant>?[] inputs)
        {
            ReliedSets = [.. inputs];
            return new([.. inputs], ReliedSets, Stored);
        }

        StoredParameterLoads IStoredParameterLoadFinder.Find(ManagedMethodBody method, HashSet<ScalarConstant>?[] values,
            HashSet<int> stored) => Entered;

        public Dictionary<int, CilInstruction> Prune(ImmutableArray<CilInstruction> instructions, int receiver,
            HashSet<ScalarConstant>?[] values)
        {
            SwitchValues = values;
            return Pruned;
        }

        public Dictionary<int, CilInstruction> Decide(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
        {
            NullTestKnown = known;
            return Tested;
        }

        IReadOnlyDictionary<int, CilInstruction> ISpanLengthReadFinder.Find(ImmutableArray<CilInstruction> instructions, int receiver,
            ScalarConstant?[] known) => Spans;

        IReadOnlyDictionary<int, CilInstruction> IDefaultStructReadFinder.Find(ManagedMethodBody method, int receiver, ScalarConstant?[] known)
        {
            StructKnown = known;
            return Structs;
        }

        public CilMethodBody Rewrite(CilMethodBody body) => Written = body;
    }
}
