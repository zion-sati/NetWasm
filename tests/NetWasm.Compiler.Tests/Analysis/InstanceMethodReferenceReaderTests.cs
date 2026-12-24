// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class InstanceMethodReferenceReaderTests
{
    private static readonly CliTypeIdentity Class = CliTypeIdentity.Named(Assembly, "Fixture", "Class", isValueType: false);
    private static readonly MethodInstanceModel Work = Instance(Method("Work", 0, isStatic: false), Class);

    private readonly Calls _calls = new();

    // newobj names its constructor too, on an object it makes itself.
    [Fact]
    public void EveryInstructionThatNamesAnInstanceMethodIsRead()
    {
        CilOperation[] operations =
        [
            CilOperation.Call, CilOperation.CallVirtual, CilOperation.LoadFunction, CilOperation.LoadVirtualFunction,
            CilOperation.LoadMethodToken, CilOperation.NewObject, CilOperation.Return,
        ];

        var read = Read([.. operations.Select((operation, offset) => I(offset, operation, Of(Work)))]);

        Assert.Equal([(0, Work), (1, Work), (2, Work), (3, Work), (4, Work)], read);
        // A method handle names its method; the resolver is asked for the others.
        Assert.Equal(operations[..4], _calls.Asked);
    }

    [Fact]
    public void AStaticAValueTypesAndAnUnresolvedMethodAreNotRead() => Assert.Empty(Read(
    [
        I(0, CilOperation.Call, Of(Instance(Method("Static", 0, isStatic: true), Class))),
        I(1, CilOperation.Call, Of(Instance("OfAStruct", isStatic: false))),
        I(2, CilOperation.LoadMethodToken, Of(Instance("OfAStruct", isStatic: false))),
        I(3, CilOperation.Call),
    ]));

    private (int, MethodInstanceModel)[] Read(CilInstruction[] code) =>
        [.. new InstanceMethodReferenceReader(_calls).Read(Body([], code))];

    private sealed class Calls : ICalledMethodResolver
    {
        internal List<CilOperation> Asked { get; } = [];

        public MethodInstanceModel? Resolve(CilInstruction instruction)
        {
            Asked.Add(instruction.Operation);
            return (instruction.Operand as CilOperand.MethodInstance)?.Value;
        }
    }
}
