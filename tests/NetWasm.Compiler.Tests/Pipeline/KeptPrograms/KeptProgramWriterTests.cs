// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramWriterTests
{
    private static readonly FieldInstanceModel Field = new(
        new(new(new("App"), 0x04000001), new(new("App"), 0x02000001), "value", CliValueKind.I4, IsStatic: true), Edited.DeclaringType, Edited.DeclaringType);

    // Two analyses make their own objects for the same method.
    [Fact]
    public void ByNameAProgramIsWrittenAlikeWhicheverObjectsItShares()
    {
        Assert.Equal(Written(KeptModelComparers.ByName, copies: false), Written(KeptModelComparers.ByName, copies: true));
        Assert.NotEqual(Written(KeptModelComparers.ByReference, copies: false), Written(KeptModelComparers.ByReference, copies: true));
    }

    [Fact]
    public void OtherModelsAreWritten()
    {
        var names = KeptModelComparers.ByName;

        Assert.False(names.Methods.Equals(Edited, Other));
        Assert.False(names.Fields.Equals(Field, Field with { DeclaringType = CliTypeIdentity.Primitive("int32", CliValueKind.I4, isValueType: true) }));
        Assert.False(names.Targets.Equals([new(Edited.DeclaringType, Edited)], [new(Edited.DeclaringType, Other)]));
        Assert.False(names.Targets.Equals([new(Edited.DeclaringType, Edited)], null));
        Assert.False(names.Methods.Equals(Edited, null));
        Assert.False(names.Methods.Equals(null, Edited));
        Assert.False(names.Fields.Equals(Field, null));
        Assert.False(names.Fields.Equals(null, Field));
    }

    private static byte[] Written(KeptModelComparers comparers, bool copies)
    {
        var models = new UnitModelWriter();
        var writer = new KeptProgramWriter(models, comparers);
        ImmutableArray<DispatchTargetModel> targets = [new(Edited.DeclaringType, Edited)];
        writer.Method(Edited);
        writer.Method(copies ? Edited with { } : Edited);
        writer.Field(Field);
        writer.Field(copies ? Field with { } : Field);
        writer.Targets(targets);
        writer.Targets(copies ? [.. targets.Select(static target => target with { })] : targets);
        return models.ToArray();
    }
}
