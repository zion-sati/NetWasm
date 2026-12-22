// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The reference to an attribute query as a person reads it: the call or the delegate that makes it, and its target and
// filter where the compile knows them.
public sealed class AttributeQueryPhraserTests
{
    private static readonly AssemblyIdentity Assembly = new("Phraser");
    private static readonly AssemblyIdentity Other = new("Other");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", false);
    private static readonly CliTypeIdentity Marker = CliTypeIdentity.Named(Assembly, "Fixtures", "Marker", false);
    private static readonly CliTypeIdentity Fallback = CliTypeIdentity.Named(Assembly, "Fixtures", "Everything", false);

    private readonly AttributeQueryPhraser _phraser = new(new Symbols());

    [Theory]
    [InlineData(CilOperation.LoadFunction, "makes a delegate or function pointer of Fixtures.Owner::GetCustomAttributes")]
    [InlineData(CilOperation.LoadVirtualFunction, "makes a delegate or function pointer of Fixtures.Owner::GetCustomAttributes")]
    [InlineData(CilOperation.LoadMethodToken, "loads the method handle of Fixtures.Owner::GetCustomAttributes")]
    public void ADelegateOrAMethodHandleNamesTheMethodItMakesOrLoads(CilOperation operation, string phrase)
    {
        Assert.Equal(phrase, _phraser.Phrase(Reference(operation, null, null)));
    }

    [Fact]
    public void ACallTheCompileDoesNotKnowTheTargetOfNamesOnlyTheMethod()
    {
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes", _phraser.Phrase(Reference(CilOperation.Call, null, null)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes", _phraser.Phrase(
            Reference(CilOperation.Call, Call(1, null, null, null), null)));
    }

    // The target is the first argument; a value the compile knows names the type, the assembly or the module, and one it
    // does not says so or names nothing.
    [Fact]
    public void ACallNamesItsTargetWhereTheCompileKnowsIt()
    {
        string Phrase(AttributeValueProof target) => _phraser.Phrase(Reference(CilOperation.Call, Call(1, null, null, null), Stack(target)));

        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner",
            Phrase(new(AttributeValueKind.Type, Owner)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on a Type known only at run time",
            Phrase(new(AttributeValueKind.RuntimeType)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on assembly Other",
            Phrase(new(AttributeValueKind.Assembly, Assembly: Other)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on the module of Other",
            Phrase(new(AttributeValueKind.Module, Assembly: Other)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes", Phrase(new(AttributeValueKind.Unknown)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes", Phrase(new(AttributeValueKind.Type)));
    }

    // The target is the argument that was first on the stack for the call, not the first value on the stack.
    [Fact]
    public void TheTargetIsTheFirstOfTheCallsArguments()
    {
        var stack = Stack(
            new AttributeValueProof(AttributeValueKind.Type, Marker),
            new AttributeValueProof(AttributeValueKind.Type, Owner),
            new AttributeValueProof(AttributeValueKind.Int32));

        var phrase = _phraser.Phrase(Reference(CilOperation.Call, Call(2, null, null, null), stack));

        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner", phrase);
    }

    // The filter is the generic argument where there is one, else the Type the call passes, else the filter the call
    // takes without naming one.
    [Fact]
    public void ACallNamesItsFilterWhereTheCompileKnowsIt()
    {
        var target = new AttributeValueProof(AttributeValueKind.Type, Owner);
        string Phrase(AttributeQueryCall call, params AttributeValueProof[] stack) =>
            _phraser.Phrase(Reference(CilOperation.Call, call, Stack([target, .. stack])));

        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner with filter Fixtures.Marker",
            Phrase(Call(1, null, Marker, null)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner with filter Fixtures.Marker",
            Phrase(Call(2, 1, null, null), new AttributeValueProof(AttributeValueKind.Type, Marker)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner",
            Phrase(Call(2, 1, null, null), new AttributeValueProof(AttributeValueKind.RuntimeType)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner with filter Fixtures.Everything",
            Phrase(Call(1, null, null, Fallback)));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner", Phrase(Call(1, null, null, null)));
    }

    // A generic filter is named even where the call also passes a Type, and a Type the call passes is named even where
    // the call takes an implicit filter.
    [Fact]
    public void TheGenericFilterOutranksTheArgumentAndTheArgumentOutranksTheImplicitFilter()
    {
        var target = new AttributeValueProof(AttributeValueKind.Type, Owner);
        var passed = new AttributeValueProof(AttributeValueKind.Type, Marker);

        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner with filter Fixtures.Everything",
            _phraser.Phrase(Reference(CilOperation.Call, Call(2, 1, Fallback, Owner), Stack(target, passed))));
        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner with filter Fixtures.Marker",
            _phraser.Phrase(Reference(CilOperation.Call, Call(2, 1, null, Fallback), Stack(target, passed))));
    }

    // A filter argument the compile cannot name is no filter: the call's implicit filter is the one a call that passes no
    // filter takes, so it does not stand in.
    [Fact]
    public void AFilterArgumentTheCompileCannotNameIsNotReplacedByTheImplicitFilter()
    {
        var target = new AttributeValueProof(AttributeValueKind.Type, Owner);

        var phrase = _phraser.Phrase(Reference(CilOperation.Call, Call(2, 1, null, Fallback),
            Stack(target, new AttributeValueProof(AttributeValueKind.RuntimeType))));

        Assert.Equal("calls Fixtures.Owner::GetCustomAttributes on Fixtures.Owner", phrase);
    }

    [Fact]
    public void AMissingSymbolFormatterIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => new AttributeQueryPhraser(null!));

    private static ImmutableArray<AttributeValueProof> Stack(params AttributeValueProof[] values) => [.. values];

    private static AttributeQueryCall Call(int arguments, int? filterArgument, CliTypeIdentity? generic, CliTypeIdentity? implicitFilter) =>
        new(AttributeQueryOperation.GetMany, arguments, filterArgument, generic, null) { ImplicitFilter = implicitFilter };

    private static AttributeQueryReference Reference(
        CilOperation operation, AttributeQueryCall? call, ImmutableArray<AttributeValueProof>? stack)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), []);
        var method = new MethodInstanceModel(
            new(new(Assembly, 2), new(Assembly, 0x02000001), "GetCustomAttributes", true, signature, 0), Owner, [], signature);
        return new(new CilInstruction(4, 9, operation, new CilOperand.MethodInstance(method)), method, call, stack);
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "Fixtures.Owner";

        public string Format(MethodDefinitionModel method) => $"Fixtures.Owner::{method.Name}";
    }
}
