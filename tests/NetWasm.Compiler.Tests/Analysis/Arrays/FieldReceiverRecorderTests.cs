// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// A field access at offset 7 of block 3 takes part as an access of its object: one held in a slot is a dereference; a
// row x[i] an earlier access in the block checked is proven non-null.
public sealed class FieldReceiverRecorderTests
{
    [Theory]
    [InlineData("ldfld", "refs=a0")]
    [InlineData("ldflda", "refs=a0")]
    [InlineData("stfld", "refs=a0")]
    [InlineData("checked", "nonnull=7 refs=a0")]
    [InlineData("stable", "refs=a0 unproven=3:7:a0 accessed=a0@3")]
    [InlineData("value", "")]
    [InlineData("exposed", "")]
    [InlineData("short stack", "")]
    [InlineData("row", "rows=a0[a1]")]
    [InlineData("row checked", "nonnull=7 rows=a0[a1]")]
    [InlineData("row exposed", "")]
    [InlineData("row value", "")]
    [InlineData("unknown", "")]
    public void AFieldAccessDereferencesItsObject(string shape, string after)
    {
        var facts = shape switch
        {
            "stable" => Facts(stable: [Arg(0)]),
            "exposed" => Facts(exposed: [Arg(0)]),
            "row exposed" => Facts(exposed: [Arg(1)]),
            _ => Facts(),
        };
        if (shape == "checked") facts.CheckedReferences.Add(Arg(0));
        if (shape == "row checked") facts.CheckedRows.Add(Row(Arg(0), From(Arg(1))));
        ArrayAccessOrigin[] origins = shape switch
        {
            "stfld" => [From(Arg(0)), From(Arg(2))],
            "short stack" => [From(Arg(0))],
            "row" or "row checked" or "row exposed" or "row value" => [RowOf(Arg(0), From(Arg(1)))],
            "unknown" => [ArrayAccessOrigin.Unknown],
            _ => [From(Arg(0))],
        };
        CliValueKind[] stack = shape switch
        {
            "stfld" => [Reference, I4],
            "value" or "row value" => [CliValueKind.ValueType],
            _ => [Reference],
        };
        var operation = shape switch
        {
            "ldflda" => CilOperation.LoadFieldAddress,
            "stfld" or "short stack" => CilOperation.StoreField,
            _ => CilOperation.LoadField,
        };

        new FieldReceiverRecorder().Record(Site(operation, origins, stack), facts);

        Assert.Equal(after, Describe(facts));
    }

    [Fact]
    public void ItRecordsTheFieldAccesses() =>
        Assert.Equal([CilOperation.LoadField, CilOperation.LoadFieldAddress, CilOperation.StoreField], new FieldReceiverRecorder().Operations);

    [Fact]
    public void MissingFactsFail() =>
        Assert.Throws<ArgumentNullException>(() =>
            new FieldReceiverRecorder().Record(Site(CilOperation.LoadField, [From(Arg(0))], [Reference]), null!));
}
