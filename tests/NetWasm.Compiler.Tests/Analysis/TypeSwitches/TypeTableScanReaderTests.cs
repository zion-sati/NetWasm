// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeTableScanReaderTests
{
    private static readonly CliTypeIdentity First = Named("First`1");
    private static readonly CliTypeIdentity Second = Named("Second`1");
    private static readonly ManagedMethodBody Lookup =
        Managed(Method("System.Type", "FindConstructedType", 1), Body(Instruction(0, CilOperation.Return)));

    [Fact]
    public void AProgramThatLooksNothingUpHasNoDefinition() => Assert.Empty(Read(ProgramOf(Caller(2, null)))!.Value);

    [Fact]
    public void ALookupWithAKnownDefinitionIsThatDefinitions() =>
        Assert.Equal([First], Read(ProgramOf(Lookup, Caller(2, First)))!.Value);

    [Fact]
    public void TwoCallsWithTheirOwnDefinitionsAreBoth()
    {
        var generic = Caller(3, Second);
        var program = ProgramOf(Lookup, Caller(2, First), Caller(4, First)) with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty
                .Add(generic.Method.CanonicalName, generic).ToProgramDictionary(),
        };

        Assert.Equal([First, Second], Read(program)!.Value.OrderBy(definition => definition.CanonicalName, StringComparer.Ordinal));
    }

    [Fact]
    public void OneCallWithAnUnknownDefinitionIsAScan() => Assert.Null(Read(ProgramOf(Lookup, Caller(2, First), Caller(3, null))));

    [Fact]
    public void ALookupNoBodyCallsIsAScan() => Assert.Null(Read(ProgramOf(Lookup)));

    [Fact]
    public void AnyOtherScanBesideAKnownLookupIsAScan() => Assert.Null(Read(ProgramOf(Lookup, Caller(2, First),
        Managed(Method("System.Type", "FindByName", 5), Body(Instruction(0, CilOperation.Return))))));

    [Fact]
    public void RejectsMissingInputs()
    {
        var lookups = new ConstructedTypeLookupReader(new NonFallthroughEntryFinder());
        Assert.Throws<ArgumentNullException>(() => new TypeTableScanReader(null!, lookups));
        Assert.Throws<ArgumentNullException>(() => new TypeTableScanReader(OperandCalledMethodResolver.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => Read(null!));
    }

    private static ImmutableArray<CliTypeIdentity>? Read(ReachableProgram program) => new TypeTableScanReader(
        OperandCalledMethodResolver.Instance, new ConstructedTypeLookupReader(new NonFallthroughEntryFinder())).Read(program);

    // A body that looks an instantiation of the definition up, or of its argument where there is none.
    private static ManagedMethodBody Caller(int token, CliTypeIdentity? definition) => Managed(
        Method("Fixture.Owner", "Find" + token, token), Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            definition is null
                ? Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0))
                : Instruction(1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(definition)),
            definition is null
                ? Instruction(2, CilOperation.Nop)
                : Instruction(2, CilOperation.MaterializeType, new CilOperand.TypeIdentity(definition)),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(Lookup.Method)),
            Instruction(4, CilOperation.Return)));
}
