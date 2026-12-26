// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Contradictions;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// Monitor.OwnershipObserved loads false over a program that names neither Monitor.Exit nor Monitor.IsEntered, and stays
// a call over one that names either, by any instruction; a program that never asks is left alone, and one that names
// either after the query folded is recorded.
public sealed class MonitorOwnershipFactProgramReducerTests
{
    private static readonly AssemblyIdentity CoreLib = new("CoreLibMonitor");
    private static readonly EntityKey MonitorKey = new(CoreLib, 0x02000001);
    private static readonly EntityKey OtherKey = new(CoreLib, 0x02000002);
    private static readonly MethodDefinitionModel Query = Method(0x06000001, MonitorKey, "OwnershipObserved");
    private static readonly MethodDefinitionModel Exit = Method(0x06000002, MonitorKey, "Exit");
    private static readonly MethodDefinitionModel IsEntered = Method(0x06000003, MonitorKey, "IsEntered");
    private static readonly MethodDefinitionModel ExitHeld = Method(0x06000004, MonitorKey, "ExitHeld");
    // Methods of those names on another type: neither the query nor an observer.
    private static readonly MethodDefinitionModel OtherQuery = Method(0x06000005, OtherKey, "OwnershipObserved");
    private static readonly MethodDefinitionModel OtherExit = Method(0x06000006, OtherKey, "Exit");

    [Fact]
    public void TheQueryLoadsFalseWhereNothingNamesAnObserver()
    {
        var specializer = new CountingSpecializer();

        var changes = Reducer(specializer).Reduce(Program(Asking(), Using(ExitHeld), Using(OtherExit), Using(OtherQuery)),
            ReachabilityRoots.Empty);

        var folded = Assert.Single(changes).Value;
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Call, CilOperation.Pop, CilOperation.Pop, CilOperation.Call,
            CilOperation.Pop, CilOperation.Return], folded.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), folded.Instructions[0].Operand);
        Assert.Equal(1, specializer.Calls);
    }

    [Theory]
    [InlineData(CilOperation.Call, "Exit")]
    [InlineData(CilOperation.Call, "IsEntered")]
    [InlineData(CilOperation.LoadFunction, "Exit")]
    [InlineData(CilOperation.LoadMethodToken, "IsEntered")]
    public void AProgramThatNamesAnObserverKeepsTheCall(CilOperation operation, string observer)
    {
        var named = observer == "Exit" ? Exit : IsEntered;

        var changes = Reducer(new CountingSpecializer()).Reduce(Program(Asking(), Using(named, operation)), ReachabilityRoots.Empty);

        Assert.Empty(changes);
    }

    [Fact]
    public void AProgramThatNeverAsksIsLeftAlone()
    {
        var types = new Types();

        var changes = new MonitorOwnershipFactProgramReducer(types, new Methods(), new CountingSpecializer(), UnrecordedProgramFacts.Instance, _contradictions)
            .Reduce(Program(Using(OtherExit), Using(Exit)), ReachabilityRoots.Empty);

        Assert.Empty(changes);
        Assert.Equal(0, types.Lookups);
    }

    // The result of a call that has been read already, as true, is dropped.
    [Fact]
    public void AnAnswerReadAlreadyIsLeftAlone()
    {
        var read = Body(0x06000020, [I(0, CilOperation.Call, Call(Query)), I(1, CilOperation.Pop), I(2, CilOperation.LoadInt32,
            new CilOperand.ConstantI4(1)), I(3, CilOperation.Pop), I(4, CilOperation.Return)]);

        var changes = Reducer(new CountingSpecializer()).Reduce(Program(read), ReachabilityRoots.Empty);

        Assert.Empty(changes);
    }

    [Fact]
    public void AnObserverAfterTheFoldIsRecorded()
    {
        var reducer = Reducer(new CountingSpecializer());
        var folded = Assert.Single(reducer.Reduce(Program(Asking()), ReachabilityRoots.Empty)).Value;
        var settled = Body(0x06000010, [.. folded.Instructions]);

        Assert.Empty(reducer.Reduce(Program(settled), ReachabilityRoots.Empty));
        Assert.Empty(reducer.Reduce(Program(settled, Using(IsEntered)), ReachabilityRoots.Empty));
        Assert.Contains("Monitor.IsEntered after its monitors stopped", Assert.Single(_contradictions.Found), StringComparison.Ordinal);
    }

    // An analysis held to a whole program that observed ownership keeps the call though it names no observer itself;
    // one held to a program that folded folds, and records it.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AHeldAnswerDecidesAndAFoldIsRecorded(bool observed, bool folds)
    {
        var facts = new ProgramFactRecorder(new ProgramFactAnswers(observed, ContextsMayChange: true, MembersMayChangeStructs: true, []));

        var changes = new MonitorOwnershipFactProgramReducer(new Types(), new Methods(), new CountingSpecializer(), facts, _contradictions)
            .Reduce(Program(Asking()), ReachabilityRoots.Empty);

        Assert.Equal(folds ? 1 : 0, changes.Count);
        Assert.Equal(!folds, facts.Answers.OwnershipObserved);
    }

    [Fact]
    public void TheDependenciesAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new MonitorOwnershipFactProgramReducer(null!, new Methods(), new CountingSpecializer(), UnrecordedProgramFacts.Instance, _contradictions));
        Assert.Throws<ArgumentNullException>(() => new MonitorOwnershipFactProgramReducer(new Types(), null!, new CountingSpecializer(), UnrecordedProgramFacts.Instance, _contradictions));
        Assert.Throws<ArgumentNullException>(() => new MonitorOwnershipFactProgramReducer(new Types(), new Methods(), null!, UnrecordedProgramFacts.Instance, _contradictions));
        Assert.Throws<ArgumentNullException>(() => new MonitorOwnershipFactProgramReducer(new Types(), new Methods(), new CountingSpecializer(), null!, _contradictions));
        Assert.Throws<ArgumentNullException>(() => new MonitorOwnershipFactProgramReducer(new Types(), new Methods(), new CountingSpecializer(), UnrecordedProgramFacts.Instance, null!));
        var reducer = Reducer(new CountingSpecializer());
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(Program(Asking()), null!));
    }

    private readonly RecordingContradictions _contradictions = new();

    private MonitorOwnershipFactProgramReducer Reducer(IMethodSpecializer specializer) =>
        new(new Types(), new Methods(), specializer, UnrecordedProgramFacts.Instance, _contradictions);

    // Asks, then calls the namesakes, which are not the query.
    private static ManagedMethodBody Asking() => Body(0x06000010,
    [
        I(0, CilOperation.Call, Call(Query)),
        I(1, CilOperation.Call, Call(OtherQuery)),
        I(2, CilOperation.Pop),
        I(3, CilOperation.Pop),
        I(4, CilOperation.Call, Call(Query)),
        I(5, CilOperation.Pop),
        I(6, CilOperation.Return),
    ]);

    private static int s_next = 0x06000100;

    private static ManagedMethodBody Using(MethodDefinitionModel method, CilOperation operation = CilOperation.Call) =>
        Body(Interlocked.Increment(ref s_next), [I(0, operation, Call(method)), I(1, CilOperation.Return)]);

    private static ReachableProgram Program(params ManagedMethodBody[] bodies) => new(null,
        bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private static CilOperand.MethodInstance Call(MethodDefinitionModel method) => new(new MethodInstanceModel(method,
        CliTypeIdentity.Named(CoreLib, "System.Threading", method.DeclaringType == MonitorKey ? "Monitor" : "Other", false), [],
        method.Signature));

    private static ManagedMethodBody Body(int token, CilInstruction[] instructions)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(CoreLib, token), OtherKey, $"User{token:x}", true, signature, 1);
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(CoreLib, "", "User", false), [], signature);
        return Managed(new CilMethodBody(definition, 2, [], [.. instructions]) { MethodInstance = method });
    }

    private static MethodDefinitionModel Method(int token, EntityKey owner, string name) =>
        new(new(CoreLib, token), owner, name, true, new MethodSignatureModel(CliTypeIdentity.Primitive("bool", CliValueKind.I4), []), 0);

    private sealed class Types : ITypeFinder
    {
        public int Lookups { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Lookups++;
            return fullName == "System.Threading.Monitor"
                ? new(MonitorKey, "System.Threading", "Monitor", false, [], [Query.Key, Exit.Key, IsEntered.Key, ExitHeld.Key])
                : throw new KeyNotFoundException(fullName);
        }
    }

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Query, Exit, IsEntered, ExitHeld, OtherQuery, OtherExit }.Single(method => method.Key == key);
    }

    private sealed class CountingSpecializer : IMethodSpecializer
    {
        public int Calls { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Calls++;
            return body;
        }
    }
}
