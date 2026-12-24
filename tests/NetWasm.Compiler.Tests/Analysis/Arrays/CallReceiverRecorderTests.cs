// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// An instance call at offset 7 of block 3, of one int argument: a callvirt checks its object as a field access does;
// a direct call checks nothing, so it is proven only by an earlier check in the block or, for a stable slot, by the
// dominance pass, and proves nothing after itself; a call on a row is proven only by an earlier check of the row.
public sealed class CallReceiverRecorderTests
{
    [Theory]
    [InlineData("callvirt", "refs=a0")]
    [InlineData("callvirt checked", "nonnull=7 refs=a0")]
    [InlineData("callvirt stable", "refs=a0 unproven=3:7:a0 accessed=a0@3")]
    [InlineData("call", "")]
    [InlineData("call checked", "nonnull=7 refs=a0")]
    [InlineData("call stable", "unproven=3:7:a0")]
    [InlineData("unresolved", "")]
    [InlineData("static", "")]
    [InlineData("exposed", "")]
    [InlineData("value", "")]
    [InlineData("short stack", "")]
    [InlineData("row", "")]
    [InlineData("row checked", "nonnull=7 rows=a0[a1]")]
    [InlineData("row callvirt checked", "nonnull=7 rows=a0[a1]")]
    [InlineData("row exposed", "rows=a0[a1]")]
    [InlineData("row value", "rows=a0[a1]")]
    [InlineData("unknown", "")]
    public void AnInstanceCallsObjectIsProvenOrDereferenced(string shape, string after)
    {
        var facts = shape switch
        {
            "callvirt stable" or "call stable" => Facts(stable: [Arg(0)]),
            "exposed" => Facts(exposed: [Arg(0)]),
            "row exposed" => Facts(exposed: [Arg(1)]),
            _ => Facts(),
        };
        if (shape is "callvirt checked" or "call checked") facts.CheckedReferences.Add(Arg(0));
        if (shape.StartsWith("row ", StringComparison.Ordinal)) facts.CheckedRows.Add(Row(Arg(0), From(Arg(1))));
        ArrayAccessOrigin[] origins = shape switch
        {
            "short stack" => [From(Arg(2))],
            "unknown" => [ArrayAccessOrigin.Unknown, From(Arg(2))],
            _ when shape.StartsWith("row", StringComparison.Ordinal) => [RowOf(Arg(0), From(Arg(1))), From(Arg(2))],
            _ => [From(Arg(0)), From(Arg(2))],
        };
        CliValueKind[] stack = shape switch
        {
            "short stack" => [I4],
            "value" or "row value" => [CliValueKind.ValueType, I4],
            _ => [Reference, I4],
        };
        var operation = shape.Contains("callvirt", StringComparison.Ordinal) || shape is "exposed" or "value" or "short stack" or "unknown"
            ? CilOperation.CallVirtual
            : CilOperation.Call;
        var callee = shape switch
        {
            "unresolved" => null,
            "static" => Callee(isStatic: true),
            _ => Callee(isStatic: false),
        };

        new CallReceiverRecorder(new OneCall(callee)).Record(Site(operation, origins, stack), facts);

        Assert.Equal(after, Describe(facts));
    }

    [Fact]
    public void ItRecordsCalls() =>
        Assert.Equal([CilOperation.Call, CilOperation.CallVirtual], new CallReceiverRecorder(new OneCall(null)).Operations);

    [Fact]
    public void MissingFactsFail() =>
        Assert.Throws<ArgumentNullException>(() => new CallReceiverRecorder(new OneCall(Callee(isStatic: false)))
            .Record(Site(CilOperation.Call, [From(Arg(0)), From(Arg(2))], [Reference, I4]), null!));

    private static MethodInstanceModel Callee(bool isStatic)
    {
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000002),
            new(ValidationTestData.Assembly, 0x02000002), "Touch", isStatic, MethodSignatureModel.Create(CliValueKind.Void, I4), 1);
        return new MethodInstanceModel(definition, CliTypeIdentity.Named(ValidationTestData.Assembly, "Fixture", "Row", isValueType: false),
            [], definition.Signature);
    }

    private sealed class OneCall(MethodInstanceModel? method) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
    }
}
