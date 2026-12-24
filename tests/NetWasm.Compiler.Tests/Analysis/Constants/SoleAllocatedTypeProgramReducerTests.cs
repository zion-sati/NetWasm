// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;
using static SoleAllocatedTypeFixtures;

// The reducer over fakes of its four actors: what it asks of each, and which rewritten bodies it publishes.
public sealed class SoleAllocatedTypeProgramReducerTests
{
    private static readonly CliTypeIdentity First = Named("First");
    private static readonly CliTypeIdentity Second = Named("Second");

    private readonly Sites _sites = new();
    private readonly Sole _sole = new();
    private readonly Folder _folder = new();
    private readonly Rewrites _rewrites = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new SoleAllocatedTypeProgramReducer(
            missing == 0 ? null! : _sites,
            missing == 1 ? null! : _sole,
            missing == 2 ? null! : _folder,
            missing == 3 ? null! : _rewrites));

    [Fact]
    public void ReduceRejectsAMissingProgram() =>
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(null!, ReachabilityRoots.Empty));

    [Fact]
    public void NoSitesReduceNothingAndNothingIsRewritten()
    {
        var program = Program(Trivial());

        var result = Reducer().Reduce(program, ReachabilityRoots.Empty);

        Assert.Empty(result);
        Assert.Same(program, _sites.Asked);
        Assert.Same(program, _sole.AskedProgram);
        Assert.Empty(_folder.Calls);
        Assert.Equal(0, _rewrites.Count);
    }

    // The types are resolved as the finder numbered them, and a site is rewritten when its type's number has an answer.
    [Fact]
    public void ASiteWhoseTypeHasAnAnswerNamesItAndItsComparisonIsFolded()
    {
        var method = TwoSites(1);
        var targets = new HashSet<int> { 3 };
        _sites.Set = new([new(method, targets, [new(1, 0), new(4, 1)])], [First, Second]);
        _sole.Answers = [Second, null];
        var program = Program(method);

        var result = Reducer().Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal([First, Second], _sole.AskedTypes);
        var reduced = Assert.Single(result);
        Assert.Equal(method.Method.CanonicalName, reduced.Key);
        Assert.Equal(new CilOperand.ExactType(Second), reduced.Value.Instructions[1].Operand);
        Assert.Equal(CilOperation.Nop, reduced.Value.Instructions[2].Operation);
        Assert.Equal(method.Body.Instructions[4], reduced.Value.Instructions[4]);
        Assert.Equal(99, reduced.Value.MaxStack);
        var fold = Assert.Single(_folder.Calls);
        Assert.Equal((1, Second), (fold.Index, fold.Exact));
        Assert.Same(targets, fold.Targets);
        Assert.Equal(1, _rewrites.Count);
    }

    [Fact]
    public void EverySiteWithAnAnswerIsRewrittenInTheMethodsOneBody()
    {
        var method = TwoSites(1);
        _sites.Set = new([new(method, new HashSet<int>(), [new(1, 0), new(4, 1)])], [First, Second]);
        _sole.Answers = [First, Second];

        var result = Reducer().Reduce(Program(method), ReachabilityRoots.Empty);

        var reduced = Assert.Single(result).Value;
        Assert.Equal(new CilOperand.ExactType(First), reduced.Instructions[1].Operand);
        Assert.Equal(new CilOperand.ExactType(Second), reduced.Instructions[4].Operand);
        Assert.Equal([1, 4], _folder.Calls.Select(call => call.Index));
        Assert.Equal(1, _rewrites.Count);
    }

    [Fact]
    public void AMethodWhoseSitesHaveNoAnswerIsNotRewritten()
    {
        var unanswered = TwoSites(1);
        var answered = TwoSites(2);
        _sites.Set = new(
            [new(unanswered, new HashSet<int>(), [new(1, 1)]), new(answered, new HashSet<int>(), [new(1, 0)])],
            [First, Second]);
        _sole.Answers = [First, null];

        var result = Reducer().Reduce(Program(unanswered, answered), ReachabilityRoots.Empty);

        Assert.Equal([answered.Method.CanonicalName], result.Keys);
        Assert.Equal(1, _rewrites.Count);
    }

    private SoleAllocatedTypeProgramReducer Reducer() => new(_sites, _sole, _folder, _rewrites);

    private static ManagedMethodBody TwoSites(int token) => Managed(token,
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        Instruction(1, CilOperation.GetObjectType),
        Instruction(2, CilOperation.Pop),
        Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
        Instruction(4, CilOperation.GetObjectType),
        Instruction(5, CilOperation.Pop),
        Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        Instruction(7, CilOperation.Return));

    private sealed class Sites : IGetTypeSiteFinder
    {
        public GetTypeSiteSet Set { get; set; } = new([], []);

        public ReachableProgram? Asked { get; private set; }

        public GetTypeSiteSet Find(ReachableProgram program)
        {
            Asked = program;
            return Set;
        }
    }

    private sealed class Sole : ISoleAllocatedTypeResolver
    {
        public ImmutableArray<CliTypeIdentity?> Answers { get; set; } = [];

        public ReachableProgram? AskedProgram { get; private set; }

        public ImmutableArray<CliTypeIdentity> AskedTypes { get; private set; }

        public ImmutableArray<CliTypeIdentity?> Resolve(ReachableProgram program, ImmutableArray<CliTypeIdentity> types)
        {
            AskedProgram = program;
            AskedTypes = types;
            return Answers;
        }
    }

    // Marks the instruction after the site, so the body the reducer publishes is shown to be the one the folder wrote to.
    private sealed class Folder : ITypeComparisonFolder
    {
        public List<(int Index, CliTypeIdentity Exact, IReadOnlySet<int> Targets)> Calls { get; } = [];

        public void Fold(
            ImmutableArray<CilInstruction> instructions,
            ImmutableArray<CilInstruction>.Builder rewritten,
            int index,
            CliTypeIdentity exact,
            IReadOnlySet<int> targets)
        {
            Calls.Add((index, exact, targets));
            rewritten[index + 1] = instructions[index + 1] with { Operation = CilOperation.Nop };
        }
    }

    private sealed class Rewrites : IMethodSpecializer
    {
        public int Count { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Count++;
            return body with { MaxStack = 99 };
        }
    }
}
