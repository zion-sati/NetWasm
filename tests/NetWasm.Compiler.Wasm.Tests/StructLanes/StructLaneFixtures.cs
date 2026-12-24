// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

// Instructions over local 0 unless another is named, in the shapes the lane finders read.
internal static class StructLaneFixtures
{
    public static CilInstruction Address(int offset, int local = 0) => Arg(offset, CilOperation.LoadLocalAddress, local);

    public static CilInstruction Load(int offset, int local = 0) => Arg(offset, CilOperation.LoadLocal, local);

    public static CilInstruction Store(int offset, int local = 0) => Arg(offset, CilOperation.StoreLocal, local);

    public static CilInstruction Clear(int offset) => At(offset, CilOperation.InitializeObject);

    public static CilInstruction Value(int offset) => At(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(offset));

    public static CilInstruction StoreField(int offset, string name) =>
        At(offset, CilOperation.StoreField, new CilOperand.FieldInstance(Field(name)));

    public static CilInstruction Call(int offset, MethodSignatureModel signature, bool isStatic = true,
        CilOperation operation = CilOperation.Call) =>
        At(offset, operation, new CilOperand.MethodInstance(Instance(signature, isStatic)));

    // A call without arguments returning a Pair.
    public static CilInstruction MakePair(int offset) => Call(offset, new(Pair, []));

    // The method with the stack each named instruction finds.
    public static StructuredMethod Entered(StructuredMethod method, params (int Offset, CliValueKind[] Stack)[] entries) =>
        method with
        {
            InstructionEntryStacks = entries.ToImmutableDictionary(entry => entry.Offset, entry => entry.Stack.ToImmutableArray()),
        };

    public static MethodRootMap Roots(params (int Offset, SafepointRootMap Point)[] safepoints) =>
        new(new(Assembly, 0x06000001), ImmutableDictionary<RootSource, int>.Empty,
            safepoints.ToImmutableDictionary(point => point.Offset, point => point.Point));

    public static IReadOnlySet<int> Locals(params int[] locals) => locals.ToHashSet();
}

// Every operation keeps lanes but a call, which can run code that takes them.
internal sealed class CallsTakeLanes : ILanePreservationClassifier
{
    public bool Preserves(CilOperation operation) => operation != CilOperation.Call;
}

internal sealed class ResultsByConvention(bool byConvention = true) : IStructResultCallClassifier
{
    public bool ReturnsByConvention(MethodInstanceModel called) => byConvention;
}
