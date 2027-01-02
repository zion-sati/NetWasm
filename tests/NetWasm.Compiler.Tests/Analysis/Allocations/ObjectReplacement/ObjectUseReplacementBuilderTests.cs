// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectUseReplacementBuilderTests
{
    private static readonly Dictionary<EntityKey, FieldLocal> Fields = new()
    {
        [FirstKey] = new(10, Int32),
        [SecondKey] = new(11, CliTypeIdentity.Primitive("u1", CliValueKind.I4)),
    };
    private static readonly CilOperand Target = new CilOperand.BranchTarget(9);
    private readonly ObjectUseReplacementBuilder _builder = new(new FieldLocalStoreBuilder(new FakeTypes()));

    private (CilOperation, CilOperand) Build(ObjectUseKind kind, CilOperation consumer, EntityKey? field = null) =>
        Assert.Single(_builder.Build(new(0, 1, kind, field), new(1, 2, consumer, Target), Fields));

    [Fact]
    public void AFieldAccessIsItsLocals()
    {
        Assert.Equal((CilOperation.LoadLocal, new CilOperand.Index(10)), Build(ObjectUseKind.Read, CilOperation.LoadField, FirstKey));
        Assert.Equal((CilOperation.StoreLocal, new CilOperand.Index(10)), Build(ObjectUseKind.Write, CilOperation.StoreField, FirstKey));
        Assert.Equal((CilOperation.LoadLocalAddress, new CilOperand.Index(10)), Build(ObjectUseKind.Address, CilOperation.LoadFieldAddress, FirstKey));
    }

    [Fact]
    public void ANarrowFieldsStoreTruncates() =>
        Assert.Equal([CilOperation.ConvertNumeric, CilOperation.StoreLocal],
            _builder.Build(new(0, 1, ObjectUseKind.Write, SecondKey), new(1, 2, CilOperation.StoreField, Target), Fields)
                .Select(static step => step.Operation));

    // The object is never null.
    [Fact]
    public void ANullTestIsDecided()
    {
        Assert.Equal((CilOperation.Branch, Target), Build(ObjectUseKind.Test, CilOperation.BranchIfTrue));
        Assert.Equal(CilOperation.Nop, Build(ObjectUseKind.Test, CilOperation.BranchIfFalse).Item1);
    }

    [Fact]
    public void ACopyAndADropAreNothing()
    {
        Assert.Equal(CilOperation.Nop, Build(ObjectUseKind.Copy, CilOperation.StoreLocal).Item1);
        Assert.Equal(CilOperation.Nop, Build(ObjectUseKind.Drop, CilOperation.Pop).Item1);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var use = new ObjectUse(0, 1, ObjectUseKind.Drop, null);
        var consumer = new CilInstruction(1, 2, CilOperation.Pop, new CilOperand.None());

        Assert.Throws<ArgumentNullException>(() => _builder.Build(null!, consumer, Fields));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(use, null!, Fields));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(use, consumer, null!));
    }
}
