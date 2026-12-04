// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// `Take(keys[i], o.F)`: a call that takes a whole array element by its fields reads them in place, at the call, when
// nothing between the element's load and the call writes memory, calls or collects. A call between, a store between, a
// call that runs no body of its own, a parameter not passed by its fields, or a selector without the classifiers keeps
// the element's copy. StructConventionDifferentialTests covers what C# programs reach.
public sealed class DirectValueLoadSelectorTests
{
    private static readonly AssemblyIdentity Assembly = new("DirectValueLoadSelectorUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly FieldInstanceModel F =
        new(new(new(Assembly, 0x04000001), new(Assembly, 0x02000003), "F", CliValueKind.I4, false), Int32, Int32);

    [Theory]
    [InlineData("in place", true)]
    [InlineData("virtual", true)]
    [InlineData("call between", false)]
    [InlineData("store between", false)]
    [InlineData("no body", false)]
    [InlineData("not by fields", false)]
    [InlineData("no classifiers", false)]
    public void ACallTakingAnElementByItsFieldsReadsItInPlace(string scenario, bool selected)
    {
        var virtualCall = scenario == "virtual";
        var take = Method(0x06000001, "Take", isStatic: !virtualCall, isVirtual: virtualCall,
            new MethodSignatureModel(Int32, [scenario == "not by fields" ? Int32 : Pair, Int32]));
        var other = Method(0x06000002, "Other", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, []));
        ImmutableArray<CilInstruction> instructions =
        [
            .. virtualCall ? [I(0, CilOperation.LoadNull)] : Array.Empty<CilInstruction>(),
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(3, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Pair)),
            .. scenario switch
            {
                "call between" => (CilInstruction[])[I(4, CilOperation.Call, new CilOperand.MethodInstance(other))],
                "store between" =>
                [
                    I(4, CilOperation.LoadNull),
                    I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                    I(6, CilOperation.StoreField, new CilOperand.FieldInstance(F)),
                    I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                ],
                _ => [I(4, CilOperation.LoadNull), I(5, CilOperation.LoadField, new CilOperand.FieldInstance(F))],
            },
            I(8, virtualCall ? CilOperation.CallVirtual : CilOperation.Call, new CilOperand.MethodInstance(take)),
            I(9, CilOperation.Pop),
        ];
        var selector = scenario == "no classifiers"
            ? new DirectValueLoadSelector()
            : new DirectValueLoadSelector(new Shapes(), new Bodies(scenario != "no body"));

        var method = Method(instructions);

        var chosen = ((IDirectValueLoadSelector)selector).Select(method);

        Assert.Equal(selected, chosen.Contains(ElementLoad(method)));
    }

    // Two elements wait for one call: a call that takes neither, between them and their call, writes either.
    [Fact]
    public void ACallBetweenLeavesEveryElementBeneathItsArgumentsCopied()
    {
        var take = Method(0x06000001, "Take", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Pair, Int32]));
        var touch = Method(0x06000002, "Touch", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Int32]));
        ImmutableArray<CilInstruction> instructions =
        [
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(3, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Pair)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            I(5, CilOperation.Call, new CilOperand.MethodInstance(touch)),
            I(6, CilOperation.Call, new CilOperand.MethodInstance(take)),
            I(7, CilOperation.Pop),
        ];

        var method = Method(instructions);

        var chosen = new DirectValueLoadSelector(new Shapes(), new Bodies(true)).Select(method);

        Assert.DoesNotContain(ElementLoad(method), chosen);
    }

    private static MethodInstanceModel Method(int token, string name, bool isStatic, bool isVirtual, MethodSignatureModel signature)
    {
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, isStatic, signature,
            1)
        { IsVirtual = isVirtual };
        return new(definition, CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false), [], signature);
    }

    private static int ElementLoad(StructuredMethod method) =>
        method.Header.Instructions.Single(static instruction => instruction.Operation == CilOperation.LoadArrayElement).Offset;

    // One block of the instructions, one after another, whose entry stacks follow each instruction's effect.
    private static StructuredMethod Method(ImmutableArray<CilInstruction> listed)
    {
        ImmutableArray<CilInstruction> instructions = [.. listed.Select(static (instruction, index) => I(index,
            instruction.Operation, instruction.Operand))];
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000009), new(Assembly, 0x02000002), "Run", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1);
        var entries = ImmutableDictionary.CreateBuilder<int, ImmutableArray<CliValueKind>>();
        var depth = 0;
        foreach (var instruction in instructions)
        {
            entries[instruction.Offset] = [.. Enumerable.Repeat(CliValueKind.I4, depth)];
            depth += instruction.Operation switch
            {
                CilOperation.LoadNull or CilOperation.LoadInt32 => 1,
                CilOperation.LoadArrayElement => -1,
                CilOperation.LoadField => 0,
                CilOperation.StoreField => -2,
                CilOperation.Pop => -1,
                CilOperation.Call or CilOperation.CallVirtual when instruction.Operand is CilOperand.MethodInstance { Value: var called } =>
                    1 - called.Signature.ParameterTypes.Length - (called.Definition.IsStatic ? 0 : 1),
                _ => throw new InvalidOperationException(instruction.Operation.ToString()),
            };
        }
        var id = new StructuredBlockId(0);
        var block = new StructuredBlockDefinition(id, instructions[0].Offset, instructions, [], new StructuredFallthroughExit(null))
        {
            EndOffset = instructions[^1].NextOffset,
        };
        return new(
            Header(new CilMethodBody(definition, 4, [], instructions)),
            id,
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(id, block),
            new StructuredSequence([new StructuredCode(new(id, StructuredBlockRole.Owner))]),
            [],
            ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            entries.ToImmutable());
    }

    // Pair passes as its two int fields.
    private sealed class Shapes : IStructResultClassifier
    {
        public StructResultShape? Classify(CliTypeIdentity type) => type == Pair
            ? new(Pair, [new(0, 4, Int32, CliValueKind.I4), new(4, 4, Int32, CliValueKind.I4)], 8)
            : null;
    }

    private sealed class Bodies(bool runs) : IStructConventionCallClassifier
    {
        public bool CallsBody(MethodInstanceModel called) => runs;
    }
}
