// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class AddressedTypeReaderTests
{
    private static readonly CliTypeIdentity Long = CliTypeIdentity.FromStackKind(CliValueKind.I8);

    // The scripted slots hold a long in local 1 and a double in argument 1.
    [Theory]
    [InlineData(CilOperation.LoadFieldAddress, "field", "I4")]
    [InlineData(CilOperation.LoadStaticFieldAddress, "static", "I4")]
    [InlineData(CilOperation.LoadFieldAddress, "volatile field", null)]
    [InlineData(CilOperation.LoadLocalAddress, "slot", "I8")]
    [InlineData(CilOperation.LoadArgumentAddress, "slot", "F8")]
    [InlineData(CilOperation.LoadArrayElementAddress, "long", "I8")]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress, "long[,]", "I8")]
    [InlineData(CilOperation.LoadLocal, "slot", null)]
    [InlineData(CilOperation.LoadField, "field", null)]
    public void AnAddressIsOfThePlacesType(CilOperation operation, string operand, string? expected)
    {
        var type = new AddressedTypeReader(Fields, new Slots()).Read(Body(new CilBuilder().Return()), new(0, 1, operation, operand switch
        {
            "field" => On(X),
            "static" => On(S),
            "volatile field" => new CilOperand.FieldInstance(new(X, AnyReference, CliTypeIdentity.Modified(Integer, AnyReference, isRequired: true))),
            "slot" => new CilOperand.Index(1),
            "long" => new CilOperand.TypeIdentity(Long),
            "long[,]" => new CilOperand.TypeIdentity(CliTypeIdentity.Array(Long, 2)),
            _ => throw new KeyNotFoundException(operand),
        }));

        Assert.Equal(expected, type?.StackKind.ToString());
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new AddressedTypeReader(null!, new Slots()));
        Assert.Throws<ArgumentNullException>(() => new AddressedTypeReader(Fields, null!));
    }

    private sealed class Slots : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, Slot slot) =>
            slot == (false, 1) ? Long : slot == (true, 1) ? CliTypeIdentity.FromStackKind(CliValueKind.F8) : null;
    }
}
