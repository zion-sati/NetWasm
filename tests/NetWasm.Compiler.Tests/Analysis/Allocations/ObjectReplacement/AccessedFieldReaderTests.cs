// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class AccessedFieldReaderTests
{
    [Fact]
    public void AFieldNamedByInstantiationHasTheInstantiationsType()
    {
        var access = new CilInstruction(0, 1, CilOperation.LoadField, new CilOperand.FieldInstance(First with { FieldType = Int64 }));

        Assert.Equal(new AccessedField(FirstKey, Int64, PairKey), new AccessedFieldReader(new Repository()).Read(access));
    }

    [Fact]
    public void AFieldNamedByDefinitionHasItsSignaturesType()
    {
        var access = new CilInstruction(0, 1, CilOperation.LoadField, new CilOperand.Entity(SecondKey));

        Assert.Equal(new AccessedField(SecondKey, Int64, PairKey), new AccessedFieldReader(new Repository()).Read(access));
    }

    [Fact]
    public void AMissingInstructionIsRefused() =>
        Assert.Throws<ArgumentNullException>(() => new AccessedFieldReader(new Repository()).Read(null!));

    private sealed class Repository : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            key == SecondKey ? Second.Definition : throw new InvalidOperationException($"{key}");
    }
}
