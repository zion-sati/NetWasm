// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static Constants.ConstantRewriteTestSupport;
using static Constants.SoleAllocatedTypeFixtures;
using static KnownTypeNameFixtures;
using static PrintedReceiverFixtures;

public sealed class PrintedReceiverProgramReducerTests
{
    private static readonly MethodInstanceModel Caller = Method(3, 7, "Report", isStatic: true, CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Third = Named("Fixture", "Third");
    private readonly Texts _texts = new();
    private readonly PrintedReceiverProgramReducer _reducer;

    public PrintedReceiverProgramReducerTests() => _reducer = new(new Receivers(), new KnownNames(), _texts);

    // One type needs no choice; GetType() still throws for a null object.
    [Fact]
    public void TheOneTypesNameIsTheText()
    {
        var body = Reduced(Prints(), Site(Caller.CanonicalName, 1, (Known, ObjectText)));

        Assert.Equal([CilOperation.LoadArgument, CilOperation.GetObjectType, CilOperation.Pop, CilOperation.LoadString, CilOperation.Return],
            body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ExactType(Known), body.Instructions[1].Operand);
        Assert.Equal("DisplayName of Known", Name(body.Instructions[3]));
        Assert.Empty(body.Locals);
        Assert.Empty(_texts.Asked);
    }

    // The last type's name is what the first choice falls back to.
    [Fact]
    public void AFewTypesNamesAreChosenBetweenByTheObject()
    {
        var body = Reduced(Prints(), Site(Caller.CanonicalName, 1, (Known, ObjectText), (Other, ObjectText), (Third, ObjectText)));

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.LoadString,
                CilOperation.LoadLocal, CilOperation.LoadString, CilOperation.Call,
                CilOperation.LoadLocal, CilOperation.LoadString, CilOperation.Call,
                CilOperation.Return,
            ],
            body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(["DisplayName of Third", "DisplayName of Known", "DisplayName of Other"],
            body.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadString).Select(Name));
        Assert.Equal([Known, Other], _texts.Asked);
        Assert.Equal([CliValueKind.ManagedReference], body.Locals);
        Assert.Single(body.LocalSignatureTypes);
        Assert.Equal(new CilOperand.Index(0), body.Instructions[1].Operand);
    }

    [Fact]
    public void EachCallKeepsItsObjectInALocalOfItsOwn()
    {
        var body = Reduced([.. Prints()[..2], Instruction(2, CilOperation.Pop), Argument(3), Call(4), Instruction(5, CilOperation.Return)],
            Site(Caller.CanonicalName, 1, (Known, ObjectText), (Other, ObjectText)),
            Site(Caller.CanonicalName, 4, (Known, ObjectText), (Other, ObjectText)));

        Assert.Equal([0, 0, 1, 1], body.Instructions.Where(static instruction => instruction.Operation is CilOperation.StoreLocal or CilOperation.LoadLocal)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value));
        Assert.Equal(2, body.Locals.Length);
    }

    public static TheoryData<int> LeftAlone => [0, 1, 2, 3, 4];

    // No type, a type with no known name, a call elsewhere, a call that is not virtual, a receiver that is an address.
    [Theory]
    [MemberData(nameof(LeftAlone))]
    public void AnyOtherCallIsLeft(int call)
    {
        var reduced = Reduce(
            call switch
            {
                3 => [Argument(0), Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(ObjectText)), Instruction(2, CilOperation.Return)],
                4 => [Argument(0), Instruction(1, CilOperation.Constrained, new CilOperand.TypeIdentity(Known)), Call(2), Instruction(3, CilOperation.Return)],
                _ => Prints(),
            },
            call switch
            {
                0 => Site(Caller.CanonicalName, 1),
                1 => Site(Caller.CanonicalName, 1, (Known, ObjectText), (Named("Fixture", "Unnamed"), ObjectText)),
                2 => Site("another method", 1, (Known, ObjectText)),
                4 => Site(Caller.CanonicalName, 2, (Known, ObjectText)),
                _ => Site(Caller.CanonicalName, 1, (Known, ObjectText)),
            });

        Assert.Empty(reduced);
    }

    [Fact]
    public void AProgramIsRequired() => Assert.Throws<ArgumentNullException>(() => _reducer.Reduce(null!, ReachabilityRoots.Empty));

    private static CilInstruction Argument(int offset) => Instruction(offset, CilOperation.LoadArgument, new CilOperand.Index(0));

    private static CilInstruction Call(int offset) => Instruction(offset, CilOperation.CallVirtual, new CilOperand.MethodInstance(ObjectText));

    private static CilInstruction[] Prints() => [Argument(0), Call(1), Instruction(2, CilOperation.Return)];

    private static string Name(CilInstruction instruction) => Text(instruction).Replace("Fixture.", "", StringComparison.Ordinal);

    private CilMethodBody Reduced(CilInstruction[] instructions, params DispatchCallSiteModel[] sites)
    {
        var reduced = Assert.Single(Reduce(instructions, sites));
        Assert.Equal(Caller.CanonicalName, reduced.Key);
        return reduced.Value;
    }

    private ImmutableDictionary<string, CilMethodBody> Reduce(CilInstruction[] instructions, params DispatchCallSiteModel[] sites)
    {
        var body = new CilMethodBody(Caller.Definition, 1, [], [.. instructions]) { MethodInstance = Caller };
        var managed = new ManagedMethodBody(Caller, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        return _reducer.Reduce(Program(managed) with { DispatchCallSites = ProgramCollections.Adopt(sites.ToDictionary(static site => site.Key)) },
            ReachabilityRoots.Empty);
    }

    private sealed class Receivers : IPrintedReceiverTypeReader
    {
        public ImmutableArray<CliTypeIdentity> Read(DispatchCallSiteModel site) => [.. site.Targets.Select(static target => target.ReceiverType)];
    }

    private sealed class KnownNames : IClosedTypeNameReader
    {
        public string? Read(TypeNameKind kind, CliTypeIdentity type) =>
            type.FullName!.EndsWith("Unnamed", StringComparison.Ordinal) ? null : $"{kind} of {type.FullName}";
    }

    private sealed class Texts : IKnownTypeTextResolver
    {
        public List<CliTypeIdentity> Asked { get; } = [];

        public MethodInstanceModel Resolve(CliTypeIdentity type)
        {
            Asked.Add(type);
            return Method(4, 9, "Choose", isStatic: true, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference);
        }
    }
}
