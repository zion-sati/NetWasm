// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// RuntimeAsync.ContextsMayChange loads false over a program in which nothing writes AmbientContextChanges.Made, and true
// over one that does; a program that never asks is left alone.
public sealed class ContextChangeFactProgramReducerTests
{
    private static readonly AssemblyIdentity CoreLib = new("CoreLibFacts");
    private static readonly EntityKey RuntimeKey = new(CoreLib, 0x02000001);
    private static readonly EntityKey ChangesKey = new(CoreLib, 0x02000002);
    private static readonly MethodDefinitionModel Query = new(new(CoreLib, 0x06000001), RuntimeKey, "ContextsMayChange", true,
        new MethodSignatureModel(CliTypeIdentity.Primitive("bool", CliValueKind.I4), []), 1);
    // Another method of that name, on a type that is not RuntimeAsync: not the query.
    private static readonly MethodDefinitionModel Namesake = Query with { Key = new(CoreLib, 0x06000002), DeclaringType = ChangesKey };
    private static readonly FieldDefinitionModel Made = new(new(CoreLib, 0x04000001), ChangesKey, "Made", CliValueKind.I4, true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheQueryLoadsFalseOnlyWhereNothingWritesTheFlag(bool written)
    {
        var asking = Body([
            I(0, CilOperation.Call, Call(Query)),
            I(1, CilOperation.Call, Call(Namesake)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Return)]);
        var specializer = new CountingSpecializer();

        var changes = Reducer(new(written ? [Made.Key] : []), specializer, UnrecordedProgramFacts.Instance).Reduce(Program(asking), ReachabilityRoots.Empty);

        var folded = Assert.Single(changes).Value;
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Call, CilOperation.Pop, CilOperation.Pop, CilOperation.Return],
            folded.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(written ? 1 : 0), folded.Instructions[0].Operand);
        Assert.Equal(1, specializer.Calls);
    }

    // An analysis held to a whole program's answer loads it without collecting writes, and records what it loaded.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldAnswerIsLoadedAndRecorded(bool mayChange)
    {
        var asking = Body([I(0, CilOperation.Call, Call(Query)), I(1, CilOperation.Pop), I(2, CilOperation.Return)]);
        var writes = new Writes(mayChange ? [] : [Made.Key]);
        var facts = new ProgramFactRecorder(new ProgramFactAnswers(OwnershipObserved: true, mayChange, MembersMayChangeStructs: true, []));

        var changes = Reducer(writes, new CountingSpecializer(), facts).Reduce(Program(asking), ReachabilityRoots.Empty);

        Assert.Equal(new CilOperand.ConstantI4(mayChange ? 1 : 0), Assert.Single(changes).Value.Instructions[0].Operand);
        Assert.Equal(0, writes.Collections);
        Assert.Equal(mayChange, facts.Answers.ContextsMayChange);
    }

    [Fact]
    public void AProgramThatNeverAsksIsLeftAlone()
    {
        var quiet = Body([I(0, CilOperation.Call, Call(Namesake)), I(1, CilOperation.Pop), I(2, CilOperation.Return)]);
        var writes = new Writes([]);

        var changes = Reducer(writes, new CountingSpecializer(), UnrecordedProgramFacts.Instance).Reduce(Program(quiet), ReachabilityRoots.Empty);

        Assert.Empty(changes);
        Assert.Equal(0, writes.Collections);
    }

    private static ContextChangeFactProgramReducer Reducer(Writes writes, IMethodSpecializer specializer, IProgramFactRecorder facts)
    {
        var query = new ProgramQueryCallClassifier(new Types(), new Members(), "System.Runtime.CompilerServices.RuntimeAsync",
            "ContextsMayChange", "a runtime async method");
        return new(writes, new Types(), new Members(), new ProgramQueryCallFinder(query), new ProgramQueryAnswerer(query, specializer), facts);
    }

    private static CilOperand.MethodInstance Call(MethodDefinitionModel method) => new(new MethodInstanceModel(method,
        CliTypeIdentity.Named(CoreLib, "", method.DeclaringType == RuntimeKey ? "RuntimeAsync" : "Other", false), [],
        method.Signature));

    private static ManagedMethodBody Body(CilInstruction[] instructions)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var definition = new MethodDefinitionModel(new(CoreLib, 0x06000010), RuntimeKey, "Asking", true, signature, 1);
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(CoreLib, "", "Asking", false), [], signature);
        return Managed(new CilMethodBody(definition, 2, [], [.. instructions]) { MethodInstance = method });
    }

    private sealed class Writes(ImmutableHashSet<EntityKey> written) : IFieldWriteCollector
    {
        public int Collections { get; private set; }

        public ImmutableHashSet<EntityKey> Collect(ReachableProgram program, ReachabilityRoots roots)
        {
            Collections++;
            return written;
        }
    }

    private sealed class Types : ITypeFinder
    {
        public TypeDefinitionModel FindType(string fullName, string feature) => fullName switch
        {
            "System.Runtime.CompilerServices.RuntimeAsync" =>
                new(RuntimeKey, "System.Runtime.CompilerServices", "RuntimeAsync", false, [], [Query.Key]),
            "System.Threading.AmbientContextChanges" =>
                new(ChangesKey, "System.Threading", "AmbientContextChanges", false, [Made.Key], [Namesake.Key]),
            _ => throw new KeyNotFoundException(fullName),
        };
    }

    private sealed class Members : IMethodRepository, IFieldRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == Query.Key ? Query : Namesake;

        public FieldDefinitionModel GetField(EntityKey key) => Made;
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
