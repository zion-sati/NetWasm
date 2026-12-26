// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class AllocationReplacementBuilderTests
{
    private static readonly Dictionary<EntityKey, FieldLocal> Fields = new() { [FirstKey] = new(10, Int32), [SecondKey] = new(11, Int64) };

    [Fact]
    public void ArgumentsAreStoredFieldsZeroedThenSet()
    {
        var constant = new CilInstruction(4, 5, CilOperation.LoadInt64, new CilOperand.ConstantI8(8));
        var allocation = Allocation(0, 0, new(SecondKey, Int64, null, constant), new(FirstKey, Int32, 1, null));
        (CilOperation, CilOperand) zero = (CilOperation.Nop, new CilOperand.None());

        var code = new AllocationReplacementBuilder(new FieldLocalStoreBuilder(new FakeTypes())).Build(allocation, [20, 21], [zero], Fields);

        Assert.Equal(
            [
                (CilOperation.StoreLocal, new CilOperand.Index(21)), (CilOperation.StoreLocal, new CilOperand.Index(20)),
                zero,
                (CilOperation.LoadInt64, new CilOperand.ConstantI8(8)), (CilOperation.StoreLocal, new CilOperand.Index(11)),
                (CilOperation.LoadLocal, new CilOperand.Index(21)), (CilOperation.StoreLocal, new CilOperand.Index(10)),
            ],
            code);
    }

    [Fact]
    public void ANarrowFieldsStoreTruncates()
    {
        var code = new AllocationReplacementBuilder(new FieldLocalStoreBuilder(new FakeTypes())).Build(
            Allocation(0, 0, new ConstructorFieldStore(FirstKey, Int32, 0, null)), [20], [],
            new Dictionary<EntityKey, FieldLocal> { [FirstKey] = new(10, CliTypeIdentity.Primitive("i2", CliValueKind.I4)) });

        Assert.Equal([CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.ConvertNumeric, CilOperation.StoreLocal],
            code.Select(static step => step.Operation));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var builder = new AllocationReplacementBuilder(new FieldLocalStoreBuilder(new FakeTypes()));

        Assert.Throws<ArgumentNullException>(() => builder.Build(null!, [], [], Fields));
        Assert.Throws<ArgumentNullException>(() => builder.Build(Allocation(0, 0), [], [], null!));
    }
}
