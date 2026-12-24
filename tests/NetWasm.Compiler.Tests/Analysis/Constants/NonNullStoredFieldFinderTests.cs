// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// Which candidates every store fills with a reference that is not null, with the value flow faked: what each recorded
// store needs, calls that return no null and other kept fields; a field lost takes the fields that need it along.
public sealed class NonNullStoredFieldFinderTests
{
    private static readonly EntityKey HolderKey = new(Assembly, 0x02000001);
    private static readonly FieldDefinitionModel First = Field(0x21);
    private static readonly FieldDefinitionModel Second = Field(0x22);
    private static readonly FieldDefinitionModel Third = Field(0x23);
    private static readonly FieldDefinitionModel Outside = Field(0x24);
    private static readonly MethodInstanceModel Storing = Method(1, returns: Void, parameters: [Object]);
    private static readonly MethodInstanceModel Quiet = Method(2, returns: Void);
    private const string NonNullCall = "Fixture.Factories::Make";
    // The stores, first's, second's and third's, at these offsets.
    private static readonly Code[] StoresAll =
    [
        Arg(0), Null(), Store(First), Arg(0), Null(), Store(Second), Arg(0), Null(), Store(Third), Ret(),
    ];

    [Fact]
    public void StoresNeedingNonNullCallsAndKeptFieldsKeepTheirFields() =>
        Assert.Equal([First.Key, Second.Key, Third.Key], Find(StoresAll,
        [
            new(First.Key, 2, [NonNullCall]), new(Second.Key, 5, [Need(First)]), new(Third.Key, 8, [Need(Second), NonNullCall]),
        ]).OrderBy(static key => key.MetadataToken));

    // A store the flow recorded nothing for may store anything.
    [Fact]
    public void AStoreTheFlowDidNotRecordLosesItsField() =>
        Assert.Equal([First.Key, Third.Key], Find(StoresAll, [new(First.Key, 2, []), new(Third.Key, 8, [])]).OrderBy(static key => key.MetadataToken));

    // A store that may store null, or needs a call that may return null.
    [Fact]
    public void AStoreThatMayBeNullLosesItsField()
    {
        Assert.Equal([Second.Key, Third.Key], Find(StoresAll, [new(First.Key, 2, null), new(Second.Key, 5, []), new(Third.Key, 8, [])]).OrderBy(static key => key.MetadataToken));
        Assert.Equal([Second.Key, Third.Key],
            Find(StoresAll, [new(First.Key, 2, ["Fixture.Factories::Maybe"]), new(Second.Key, 5, []), new(Third.Key, 8, [])]).OrderBy(static key => key.MetadataToken));
    }

    // Third needs second, which needs first: losing first loses all three, whatever order the stores come in.
    [Fact]
    public void ALostFieldTakesEveryFieldThatNeedsItAlong()
    {
        Assert.Empty(Find(StoresAll, [new(First.Key, 2, null), new(Second.Key, 5, [Need(First)]), new(Third.Key, 8, [Need(Second)])]));
        Assert.Empty(Find(StoresAll, [new(Third.Key, 8, [Need(Second)]), new(Second.Key, 5, [Need(First)]), new(First.Key, 2, null)]));
    }

    // A need of a field that is no candidate is a need nothing satisfies.
    [Fact]
    public void ANeedOfAFieldThatIsNoCandidateLosesTheField() =>
        Assert.Equal([First.Key, Third.Key],
            Find(StoresAll, [new(First.Key, 2, []), new(Second.Key, 5, [Need(Outside)]), new(Third.Key, 8, [])]).OrderBy(static key => key.MetadataToken));

    // A store in code that cannot run, which the validator gave no stack, is no store; a store of a field that is no
    // candidate is not read.
    [Fact]
    public void AStoreThatCannotRunOrOfAnotherFieldIsIgnored()
    {
        Code[] code = [Arg(0), Null(), Store(First), Ret(), Arg(0), Null(), Store(Second), Ret()];
        Assert.Equal([First.Key, Second.Key, Third.Key], Find(code, [new(First.Key, 2, [])]).OrderBy(static key => key.MetadataToken));
        Assert.Equal([First.Key, Second.Key, Third.Key],
            Find([Arg(0), Null(), Store(Outside), Ret()], [], candidates: [First, Second, Third]).OrderBy(static key => key.MetadataToken));
    }

    // Only a body that stores a candidate is solved.
    [Fact]
    public void OnlyABodyThatStoresACandidateIsSolved()
    {
        var flow = new RecordedFlow([new(First.Key, 2, [])]);
        Find(StoresAll, [], flow: flow);
        Assert.Equal([Storing], flow.Solved);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var finder = new NonNullStoredFieldFinder(new RecordedFlow([]), new Returns());
        var program = Program([]);
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, [], new Dictionary<EntityKey, FieldDefinitionModel>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(program, null!, new Dictionary<EntityKey, FieldDefinitionModel>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(program, [], null!));
    }

    private static FieldDefinitionModel Field(int token) =>
        new(new(Assembly, 0x04000000 + token), HolderKey, $"f{token:x}", CliValueKind.ManagedReference, false);

    private static string Need(FieldDefinitionModel field) => NonNullFlow.FieldNeed(field.Key);

    private static Code Store(FieldDefinitionModel field) => (CilOperation.StoreField, new CilOperand.FieldInstance(new(field, Owner, Object)));

    private static ImmutableHashSet<EntityKey> Find(Code[] code, NonNullFieldStore[] stores, FieldDefinitionModel[]? candidates = null,
        RecordedFlow? flow = null)
    {
        ManagedMethodBody[] bodies = [Body(Storing, code), Body(Quiet, [Ret()])];
        return new NonNullStoredFieldFinder(flow ?? new RecordedFlow(stores), new Returns())
            .Find(Program(bodies), bodies, (candidates ?? [First, Second, Third]).ToDictionary(static field => field.Key, static field => field));
    }

    private static ReachableProgram Program(ManagedMethodBody[] bodies) =>
        new(null, bodies.ToDictionary(static body => body.Method.Definition.Key, static body => body).ToProgramDictionary(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private sealed class RecordedFlow(NonNullFieldStore[] stores) : INonNullValueFlow
    {
        public List<MethodInstanceModel> Solved { get; } = [];

        public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
        {
            lock (Solved) Solved.Add(method.Method);
            return new([], null!, null) { FieldStores = [.. stores] };
        }
    }

    private sealed class Returns : INonNullReturnFinder
    {
        public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
            new(new HashSet<string>(StringComparer.Ordinal) { NonNullCall }, sites);
    }
}
