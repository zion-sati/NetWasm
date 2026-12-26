// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectReplacementWriterTests
{
    private readonly Splices _splices = new();

    private ObjectReplacementWriter Writer() =>
        new(new LocalZeroingWriter(), new AllocationReplacementBuilder(Stores), new ObjectUseReplacementBuilder(Stores), _splices);

    private static readonly FieldLocalStoreBuilder Stores = new(new FakeTypes());

    // The first type's fields in metadata order, then its constructors' arguments, then the next type's.
    [Fact]
    public void LocalsAreAddedTypeByTypeFieldsFirst()
    {
        var body = Body(new CilBuilder().New(0).Load(0).Access(CilOperation.LoadField, Second).Op(CilOperation.Pop).New(1).Return());
        var fields = ImmutableDictionary<EntityKey, CliTypeIdentity>.Empty.Add(SecondKey, Int64).Add(FirstKey, Int32);
        var first = new ReplaceableObject([Allocation(0, 0, new ConstructorFieldStore(FirstKey, Int32, 0, null)) with { Constructor = Constructor(2, Int32) }],
            [new(2, 3, ObjectUseKind.Read, SecondKey)], fields);
        var second = new ReplaceableObject([Allocation(5, 1)], [], fields.Remove(SecondKey));

        Assert.Same(_splices.Result, Writer().Write(body, [first, second]));

        Assert.Equal([Pair, Pair, Pair, Int32, Int64, Int32, Int32], _splices.Body!.LocalSignatureTypes);
        Assert.Equal(_splices.Body.LocalSignatureTypes.Select(static type => type.StackKind), _splices.Body.Locals);
        Assert.Equal(
            [
                "0: StoreLocal 5, LoadInt32, StoreLocal 3, LoadInt64, StoreLocal 4, LoadLocal 5, StoreLocal 3",
                "1: Nop", "2: Nop", "3: LoadLocal 4", "5: LoadInt32, StoreLocal 6", "6: Nop",
            ],
            _splices.Replaced!.OrderBy(static pair => pair.Key).Select(static pair => $"{pair.Key}: " + string.Join(", ",
                pair.Value.Select(static code => code.Operand is CilOperand.Index { Value: var local } ? $"{code.Operation} {local}" : $"{code.Operation}"))));
    }

    // Tokens only order the fields of one assembly.
    [Fact]
    public void FieldsAreOrderedByAssemblyBeforeToken()
    {
        var earlier = new EntityKey(new AssemblyIdentity("a"), 0x04000009);
        var fields = ImmutableDictionary<EntityKey, CliTypeIdentity>.Empty.Add(FirstKey, Int32).Add(earlier, Int64);

        Writer().Write(Body(new CilBuilder().New(0).Return()), [new([Allocation(0, 0)], [], fields)]);

        Assert.Equal([Int64, Int32], _splices.Body!.LocalSignatureTypes[3..]);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!, []));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(Body(new CilBuilder().Return()), null!));
    }

    private sealed class Splices : IReplacedInstructionSplicer
    {
        public CilMethodBody Result { get; } = ObjectReplacementFixtures.Body(new CilBuilder().Return());

        public CilMethodBody? Body { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<(CilOperation Operation, CilOperand Operand)>>? Replaced { get; private set; }

        public CilMethodBody Splice(
            CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<(CilOperation Operation, CilOperand Operand)>> replaced)
        {
            (Body, Replaced) = (body, replaced);
            return Result;
        }
    }
}
