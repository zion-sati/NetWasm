// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class FieldDescriptorWriterTests
{
    [Theory]
    [InlineData(false, false, false, "None")]
    [InlineData(true, false, false, "Static")]
    [InlineData(false, true, false, "InitOnly")]
    [InlineData(true, false, true, "Static, Literal")]
    public void AFieldsDescriptorSaysWhatItIs(bool isStatic, bool isInitOnly, bool isLiteral, string expected)
    {
        var (owners, fields, names) = (new DescriptorShapes.Owners(), new DescriptorShapes.Fields(), new DescriptorShapes.Names());
        var field = new FieldInstanceModel(
            new FieldDefinitionModel(
                DescriptorShapes.Key(0x04000001),
                DescriptorShapes.Key(0x02000001),
                "Value",
                DescriptorShapes.Integer,
                isStatic)
            {
                IsInitOnly = isInitOnly,
                IsLiteral = isLiteral,
            },
            DescriptorShapes.Owner,
            DescriptorShapes.Integer);

        var bytes = new FieldDescriptorWriter(owners, fields, names, new DescriptorShapes.TypeIds())
            .Write(DescriptorShapes.Reserved(field));

        Assert.Equal([77, 0, 0, 0, 0, 0, 0, 0], bytes);
        Assert.Equal([DescriptorShapes.Owner], owners.Written);
        Assert.Equal([(field.CanonicalName, "Value")], names.Written);
        Assert.Equal(
            [
                ("Flags", DescriptorValue.Number((int)Enum.Parse<RuntimeMemberDescriptorFlags>(expected))),
                ("FieldTypeId", DescriptorValue.Number(2)),
            ],
            fields.Written);
    }
}
