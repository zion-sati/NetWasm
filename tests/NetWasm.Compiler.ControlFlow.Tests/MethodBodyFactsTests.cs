// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

public sealed class MethodBodyFactsTests
{
    private static readonly CliTypeIdentity Named = CliTypeIdentity.Named(Assembly, "", "Named", false);

    // What each instruction tells of its method.
    public static TheoryData<CilOperation, string, string> Instructions => new()
    {
        { CilOperation.MaterializeType, "type", "static type object" },
        { CilOperation.MaterializeType, "none", "" },
        { CilOperation.GetObjectType, "exact", "static type object" },
        { CilOperation.GetObjectType, "none", "object type" },
        { CilOperation.CreateReadOnlySpanFromRva, "none", "constant data" },
        { CilOperation.LoadStaticDataElement, "none", "constant data" },
        { CilOperation.NewBoundedRectangularArray, "type", "bounded array" },
        { CilOperation.NewRectangularArray, "type", "" },
    };

    [Theory]
    [MemberData(nameof(Instructions))]
    public void AnInstructionIsTheFactItMakes(CilOperation operation, string operand, string fact)
    {
        var instruction = new CilInstruction(0, 1, operation, operand switch
        {
            "type" => new CilOperand.TypeIdentity(Named),
            "exact" => new CilOperand.ExactType(Named),
            _ => new CilOperand.None(),
        });

        var facts = MethodBodyFacts.Of(Of([instruction, I(1, CilOperation.Return)]));

        Assert.Equal(fact == "static type object" ? [instruction] : [], facts.StaticTypeObjects);
        Assert.Equal(fact == "constant data" ? [instruction] : [], facts.ConstantData);
        Assert.Equal((fact == "object type", fact == "bounded array", false), (facts.ReadsObjectType, facts.CreatesBoundedArray, facts.HasFilter));
        Assert.Equal([Named], facts.LocalTypes);
        Assert.Equal(2, facts.Instructions.Length);
    }

    [Fact]
    public void AFilterCounts()
    {
        var body = Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.LoadNull),
            I(1, CilOperation.Throw),
            I(2, CilOperation.Pop),
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(4, CilOperation.EndFilter),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.Return)) with
        { ExceptionRegions = [new(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2)] };

        Assert.True(MethodBodyFacts.Of(body).HasFilter);
    }

    [Fact]
    public void AnAskedMemberCounts()
    {
        var asked = new AskedMember(MemberLookupKind.Field, "Old");

        Assert.Equal([asked], MethodBodyFacts.Of(Of([I(0, CilOperation.Return)]) with { AskedMembers = [asked] }).AskedMembers);
    }

    [Fact]
    public void AnAskedAttributeCounts() =>
        Assert.Equal([Named], MethodBodyFacts.Of(Of([I(0, CilOperation.Return)]) with { AskedAttributes = [Named] }).AskedAttributes);

    [Fact]
    public void NeedsTheBody() => Assert.Throws<ArgumentNullException>("body", () => MethodBodyFacts.Of(null!));

    private static CilMethodBody Of(ImmutableArray<CilInstruction> instructions) =>
        Body(CliValueKind.Void, 8, [], [.. instructions]) with { LocalSignatureTypes = [Named] };
}
