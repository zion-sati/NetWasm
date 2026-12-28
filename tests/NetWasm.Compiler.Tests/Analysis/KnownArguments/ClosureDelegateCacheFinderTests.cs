// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand, int Height);

// `c; ldfld <>9__0; dup; brtrue next; pop; c; c; ldftn; newobj; dup; stloc t; stfld <>9__0; ldloc t; next:`.
public sealed class ClosureDelegateCacheFinderTests
{
    private static readonly EntityKey Cache = new(Assembly, 0x04000009);
    private static readonly EntityKey Captured = new(Assembly, 0x0400000A);
    private static readonly EntityKey Parent = new(Assembly, 0x0400000B);
    private static readonly MethodInstanceModel Lambda = Method("Lambda", 50, 2, isStatic: false);

    [Fact]
    public void TheDelegateAClosureKeepsIsFoundEachTimeItIsTaken()
    {
        var fields = new Fields();

        Assert.Equal([new(0, 1, 5, 13), new(14, 15, 19, 27)], Finder(fields).Find(Of([.. Kept(), Used(), .. Kept(14), Used(), End()])));
        Assert.Equal([(Cache, DelegateConstructor.CanonicalName, Lambda.CanonicalName)], fields.Asked.Distinct());
    }

    [Fact]
    public void AClosureIsFollowedThroughItsParentAndPastNops()
    {
        Code[] load = [Local(CilOperation.LoadArgument, 1, 0), Field(CilOperation.LoadField, Parent, 1)];
        var kept = Kept();
        Code[] code =
        [
            .. load, Row(CilOperation.Nop, 1), kept[1], Row(CilOperation.Nop, 1), kept[2], Branch(21), kept[4], .. load, .. load, Row(CilOperation.Nop, 2), .. kept[7..13],
            Row(CilOperation.Nop, 1), Row(CilOperation.Nop, 1), Row(CilOperation.Nop, 1), Used(), End(),
        ];

        Assert.Equal([new(0, 3, 8, 19)], Finder(new Fields()).Find(Of([.. code[..6], Branch(19), .. code[7..]])));
    }

    [Theory]
    [InlineData("a field C# does not name so")]
    [InlineData("a field that holds others")]
    [InlineData("another field is stored")]
    [InlineData("another local is loaded")]
    [InlineData("stored in another closure")]
    [InlineData("made over another closure")]
    [InlineData("made over null")]
    [InlineData("stored in null")]
    [InlineData("taken from null")]
    [InlineData("something before the closure is loaded again")]
    [InlineData("tested the other way")]
    [InlineData("goes elsewhere")]
    [InlineData("entered from elsewhere")]
    [InlineData("entered part way")]
    [InlineData("an unknown constructor")]
    [InlineData("an unknown function")]
    [InlineData("nothing after")]
    [InlineData("nothing but loads after")]
    [InlineData("cut short")]
    [InlineData("nothing before")]
    public void AnythingElseIsNotFound(string why)
    {
        var kept = Kept();
        Code other = Local(CilOperation.LoadLocal, 2, 0), none = Row(CilOperation.LoadNull, 0);
        Code[] code = why switch
        {
            "a field C# does not name so" => [kept[0], Field(CilOperation.LoadField, Captured, 1), .. kept[2..11], Field(CilOperation.StoreField, Captured, 3), kept[12]],
            "another field is stored" => [.. kept[..11], Field(CilOperation.StoreField, Captured, 3), kept[12]],
            "another local is loaded" => [.. kept[..12], other],
            "stored in another closure" => [.. kept[..5], other, .. kept[6..]],
            "made over another closure" => [.. kept[..6], other, .. kept[7..]],
            "made over null" => [.. kept[..6], none, .. kept[7..]],
            "stored in null" => [.. kept[..5], none, .. kept[6..]],
            "taken from null" => [none, .. kept[1..]],
            "something before the closure is loaded again" => [.. kept[..5], other, .. kept[5..]],
            "tested the other way" => [.. kept[..3], Row(CilOperation.BranchIfFalse, 2, new CilOperand.BranchTarget(13)), .. kept[4..]],
            "goes elsewhere" => [.. kept[..3], Branch(14), .. kept[4..]],
            "an unknown constructor" => [.. kept[..8], Row(CilOperation.NewObject, 3), .. kept[9..]],
            "an unknown function" => [.. kept[..7], Row(CilOperation.LoadFunction, 2), .. kept[8..]],
            "nothing after" => kept,
            "nothing but loads after" => kept[..7],
            "cut short" => kept[..3],
            "nothing before" => kept[1..],
            _ => kept,
        };
        Code[] end = why switch
        {
            "nothing after" or "nothing but loads after" or "cut short" => [],
            "entered from elsewhere" => [Used(), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(13))],
            "entered part way" => [Used(), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(5))],
            _ => [Used(), End()],
        };

        Assert.Empty(Finder(new Fields { Holds = why != "a field that holds others" }).Find(Of([.. code, .. end])));
    }

    [Fact]
    public void PartsAreRequired()
    {
        var (fields, entries) = (new Fields(), new NonFallthroughEntryFinder());
        Assert.Throws<ArgumentNullException>("fields", () => new ClosureDelegateCacheFinder(null!, fields, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("cachedFields", () => new ClosureDelegateCacheFinder(fields, null!, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("calledMethods", () => new ClosureDelegateCacheFinder(fields, fields, null!, entries));
        Assert.Throws<ArgumentNullException>("entries", () => new ClosureDelegateCacheFinder(fields, fields, Resolver.Instance, null!));
        Assert.Throws<ArgumentNullException>("body", () => Finder(fields).Find(null!));
    }

    private static ClosureDelegateCacheFinder Finder(Fields fields) => new(fields, fields, Resolver.Instance, new NonFallthroughEntryFinder());

    private static CilMethodBody Of(Code[] rows) => Body(Method("Owner", 1, 2, returns: false), rows) with
    {
        Locals = [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference],
        LocalSignatureTypes = [Object, Comparison, Object],
    };

    // Local 0 is the closure, local 1 the delegate on its way to the field.
    private static Code[] Kept(int start = 0) =>
    [
        Local(CilOperation.LoadLocal, 0, 0), Field(CilOperation.LoadField, Cache, 1), Row(CilOperation.Duplicate, 1), Branch(start + 13), Row(CilOperation.Pop, 1),
        Local(CilOperation.LoadLocal, 0, 0), Local(CilOperation.LoadLocal, 0, 1), Calls(CilOperation.LoadFunction, Lambda, 2),
        Calls(CilOperation.NewObject, DelegateConstructor, 3), Row(CilOperation.Duplicate, 2), Local(CilOperation.StoreLocal, 1, 3),
        Field(CilOperation.StoreField, Cache, 2), Local(CilOperation.LoadLocal, 1, 0),
    ];

    private static Code Used() => Row(CilOperation.Pop, 1);

    private static Code End() => Row(CilOperation.Return, 0);

    private static Code Branch(int target) => Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(target));

    private static Code Local(CilOperation operation, int local, int height) => Row(operation, height, new CilOperand.Index(local));

    private static Code Field(CilOperation operation, EntityKey field, int height) => Row(operation, height, new CilOperand.Entity(field));

    private sealed class Fields : IFieldRepository, ICachedDelegateFieldClassifier
    {
        internal bool Holds { get; init; } = true;

        internal List<(EntityKey, string, string)> Asked { get; } = [];

        public FieldDefinitionModel GetField(EntityKey key) => new(key, new EntityKey(Assembly, 0x02000002),
            key == Cache ? "<>9__0" : key == Captured ? "captured" : "CS$<>8__locals1", CliValueKind.ManagedReference, false);

        public bool HoldsOnly(CilOperand field, MethodInstanceModel constructor, MethodInstanceModel method)
        {
            Asked.Add((CilOperands.FieldKey(field), constructor.CanonicalName, method.CanonicalName));
            return Holds;
        }
    }
}
