// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadKeyReaderTests
{
    // A slot's field lives where the containers say; a static in no slot, as an object's field.
    [Fact]
    public void AKeySaysWhereItsFieldLivesAndWhatItHolds()
    {
        var reader = new FieldLoadKeyReader(new Pointed(), new FieldStorageClassifier());
        var body = Body(new CilBuilder().Return());

        Assert.Equal(Key(First, X, FieldContainer.Pointed), reader.Read(body, First, On(X), FieldOperand.Describe(On(X), Fields)!.Value));
        Assert.Equal(Key(null, S), reader.Read(body, null, On(S), FieldOperand.Describe(On(S), Fields)!.Value));
        var reference = new CilOperand.FieldInstance(new(S, AnyReference, AnyReference));
        Assert.Equal(FieldStorage.References, reader.Read(body, null, reference, FieldOperand.Describe(reference, Fields)!.Value).Storage);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new FieldLoadKeyReader(null!, new FieldStorageClassifier()));
        Assert.Throws<ArgumentNullException>(() => new FieldLoadKeyReader(new Pointed(), null!));
    }

    private sealed class Pointed : IFieldContainers
    {
        public FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand) => FieldContainer.Pointed;
    }
}
