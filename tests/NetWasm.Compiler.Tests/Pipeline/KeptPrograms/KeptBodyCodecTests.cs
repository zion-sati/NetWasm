// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

/// <summary>What a kept body says is what it said, and a new member of a body or an operand fails here until it is kept.</summary>
public sealed class KeptBodyCodecTests(KeptProgramCodecTests.CompiledProgram compiled) : IClassFixture<KeptProgramCodecTests.CompiledProgram>
{
    // The analysis makes the proofs again.
    private static readonly string[] Proofs = [nameof(CilMethodBody.ArrayBoundsProof), nameof(CilMethodBody.IntegerCheckProof), nameof(CilMethodBody.ArrayStoreProof)];

    private readonly MethodInstanceModel _method = compiled.Program.MethodInstances.Values.First();
    private readonly FieldInstanceModel _field = compiled.Program.ConstructedFields.Values.First();

    public static TheoryData<string> Members => [.. Of(typeof(CilMethodBody)).Except(Proofs)];

    public static TheoryData<string> InstructionMembers => [.. Of(typeof(CilInstruction))];

    // Decoded code holds no switch.
    public static TheoryData<string> Operands =>
        [.. typeof(CilOperand).GetNestedTypes().Select(static type => type.Name).Except([nameof(CilOperand.SwitchTargets)])];

    [Theory]
    [MemberData(nameof(Members))]
    public void ABodyKeepsEveryMember(string name)
    {
        var member = typeof(CilMethodBody).GetProperty(name)!;
        var body = EveryMemberSet();

        var expected = ModelText.Of(member.GetValue(body));

        // Methods and what is computed from the code are never empty.
        Assert.True(member.SetMethod is null || expected != ModelText.Of(member.GetValue(new CilMethodBody(null!, 0, [], []))), name);
        Assert.Equal(expected, ModelText.Of(member.GetValue(RoundTrip(body))));
    }

    [Theory]
    [MemberData(nameof(InstructionMembers))]
    public void AnInstructionKeepsEveryMember(string name)
    {
        var member = typeof(CilInstruction).GetProperty(name)!;
        var body = EveryMemberSet();

        Assert.Equal(body.Instructions.Select(instruction => ModelText.Of(member.GetValue(instruction))),
            RoundTrip(body).Instructions.Select(instruction => ModelText.Of(member.GetValue(instruction))));
    }

    [Theory]
    [MemberData(nameof(Operands))]
    public void AnOperandKeepsWhatItNames(string kind)
    {
        var operand = AllOperands().Single(operand => operand.GetType().Name == kind);

        var read = RoundTrip(Body(new CilInstruction(3, 5, CilOperation.Nop, operand))).Instructions.Single().Operand;

        Assert.Equal(ModelText.Of(operand), ModelText.Of(read));
        Assert.Same(operand.GetType(), read.GetType());
    }

    [Fact]
    public void AnUnknownOperandIsNeitherWrittenNorRead()
    {
        Assert.Throws<InvalidOperationException>(() => Write(Body(new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.SwitchTargets([])))));
        var writer = new UnitModelWriter();
        foreach (var number in (int[])[0, 1, (int)CilOperation.Nop, 99]) writer.Int(number);
        Assert.Throws<InvalidDataException>(() => new KeptInstructionReader().Read(Reader(writer)));
    }

    // Everything the analysis may leave in a program's bodies.
    [Fact]
    public void EveryBodyOfAProgramReadsAsItWas() => Assert.All(compiled.Program.Methods.Values.Concat(compiled.Program.ConstructedMethods.Values), body =>
    {
        var read = RoundTrip(body.Body);
        Assert.All(Of(typeof(CilMethodBody)).Except(Proofs).Except([nameof(CilMethodBody.Instructions)]).Select(static name => typeof(CilMethodBody).GetProperty(name)!),
            member => Assert.Equal(ModelText.Of(member.GetValue(body.Body)), ModelText.Of(member.GetValue(read))));
        Assert.Equal(body.Body.Instructions.Select(static instruction => ModelText.Of(instruction)), read.Instructions.Select(static instruction => ModelText.Of(instruction)));
    });

    private static IEnumerable<string> Of(Type type) => type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        .Select(static property => property.Name).Where(static name => name != "EqualityContract");

    private CilMethodBody RoundTrip(CilMethodBody body) => new KeptBodyReader(new KeptInstructionReader())
        .Read(body.MethodInstance!, MethodBodyFacts.Of(body), Reader(Write(body)));

    private static UnitModelWriter Write(CilMethodBody body)
    {
        var writer = new UnitModelWriter();
        new KeptBodyWriter(new KeptInstructionWriter()).Write(body, new(writer, KeptModelComparers.ByReference));
        return writer;
    }

    private KeptProgramReader Reader(UnitModelWriter writer) => new(new UnitModelReader(writer.ToArray(), compiled.Methods, compiled.Fields));

    private CilMethodBody Body(params CilInstruction[] instructions) => new(_method.Definition, 2, [CliValueKind.F8, CliValueKind.I4], [.. instructions]) { MethodInstance = _method };

    private IEnumerable<CilOperand> AllOperands()
    {
        var type = _method.DeclaringType;
        return
        [
            new CilOperand.None(), new CilOperand.ConstantI4(-5), new CilOperand.ConstantI8(long.MinValue + 1), new CilOperand.ConstantF4(-0f),
            new CilOperand.ConstantF8(double.Epsilon), new CilOperand.Index(3), new CilOperand.BranchTarget(7), new CilOperand.Entity(_method.Definition.Key),
            new CilOperand.MethodInstance(_method), new CilOperand.FieldInstance(_field), new CilOperand.TypeIdentity(type), new CilOperand.ExactType(type),
            new CilOperand.NeverRuns { RuledOut = true, Unmade = _method.Definition.DeclaringType }, new CilOperand.CallSite(_method.Signature, true), new CilOperand.NumericConversion(16, true, false, true, false),
            new CilOperand.UserString("text"), new CilOperand.ArrayInitializerData(_field), new CilOperand.VectorBytes(4, -9),
            new CilOperand.ReadOnlySpanData(_field, type, _field.FieldType, 6),
        ];
    }

    private CilMethodBody EveryMemberSet() => Body(
        new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        new CilInstruction(1, 2, CilOperation.Return, new CilOperand.None())
        {
            OriginalOffset = 9,
            SequencePointOffset = 8,
            CallSite = long.MaxValue,
            InlinedFrom = new("inner", InlineChain.Of(_method, null)),
            Suspends = true,
        }) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
        LocalSignatureTypes = [_method.DeclaringType],
        SuspensionPoints = [new(1, "place", "kept")],
        YoungThisAtEntry = true,
        NonNullArguments = [2],
        NonNullFields = [_field.Definition.Key],
        EffectFreeCallees = ["free"],
        InlinedMethods = ["inlined"],
        Inlining = new InliningCost(4, 5),
        PinnedLocals = [1],
        InitializesLocals = true,
        MissingMember = new(MissingMemberKind.Type, "Gone", "M", 1, "message") { Assembly = "Other" },
        GenericRecursion = new("M", "message"),
        UndefinedAccessor = new("M", "reason"),
        OptimizesAgain = true,
        AskedAttributes = [_method.DeclaringType],
        AskedMembers = [new(MemberLookupKind.Property, "Old")],
    };
}
