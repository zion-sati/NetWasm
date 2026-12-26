// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Reductions;

public sealed class NewReferenceDetectorTests
{
    private static readonly CliTypeIdentity Allocated = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Never = CliTypeIdentity.FromStackKind(CliValueKind.I8);
    private static readonly CilOperand Field = new CilOperand.FieldInstance(new(
        new(new(new("Fields"), 0x04000001), new(new("Fields"), 0x02000001), "Value", Allocated, true), Allocated, Allocated));

    // GetType() on an object whose class is known names a class the program makes objects of already.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AKnownObjectTypeIsNewWhereTheProgramAllocatesNoSuchObject(bool allocated, bool isNew) =>
        Assert.Equal(isNew, Detect(
            Instruction(0, CilOperation.GetObjectType, new CilOperand.None()),
            Instruction(0, CilOperation.GetObjectType, new CilOperand.ExactType(allocated ? Allocated : Never))));

    [Fact]
    public void AnObjectTypeTheOriginalDidNotAskForIsNew() =>
        Assert.True(Detect(Instruction(0, CilOperation.LoadNull), Instruction(0, CilOperation.GetObjectType, new CilOperand.ExactType(Allocated))));

    // A constrained GetType() names its type for the program, unlike one an optimization worked out.
    [Fact]
    public void AConstrainedObjectTypeIsNew() =>
        Assert.True(Detect(
            Instruction(0, CilOperation.GetObjectType, new CilOperand.None()),
            Instruction(0, CilOperation.GetObjectType, new CilOperand.TypeIdentity(Allocated))));

    // The address popped at once runs the static constructor the load ran; an address in use can write the field.
    [Theory]
    [InlineData(CilOperation.Pop, false)]
    [InlineData(CilOperation.Duplicate, true)]
    public void AStaticFieldAddressIsNewWhereItIsUsed(CilOperation next, bool isNew) =>
        Assert.Equal(isNew, new NewReferenceDetector().Detect(
            Body(Instruction(0, CilOperation.LoadStaticField, Field), Instruction(1, CilOperation.Return)),
            Body(Instruction(0, CilOperation.LoadStaticFieldAddress, Field), Instruction(1, next), Instruction(2, CilOperation.Return)), Types));

    [Fact]
    public void NeedsItsInputs()
    {
        var detector = new NewReferenceDetector();
        var body = Body(Instruction(0, CilOperation.Return));
        Assert.Throws<ArgumentNullException>("original", () => detector.Detect(null!, body, Types));
        Assert.Throws<ArgumentNullException>("changed", () => detector.Detect(body, null!, Types));
        Assert.Throws<ArgumentNullException>("allocatedTypes", () => detector.Detect(body, body, null!));
    }

    private static ImmutableHashSet<CliTypeIdentity> Types => [Allocated];

    private static bool Detect(CilInstruction original, CilInstruction changed) => new NewReferenceDetector().Detect(
        Body(original, Instruction(1, CilOperation.Return)), Body(changed, Instruction(1, CilOperation.Return)), Types);
}
