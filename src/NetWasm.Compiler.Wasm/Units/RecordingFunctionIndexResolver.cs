// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A function index resolver that records each index emission writes as a value. A unit
/// holding one is reused only while the function keeps its index.
/// </summary>
internal sealed class RecordingFunctionIndexResolver(
    IFunctionIndexResolver inner,
    IUnitDependencyRecorder recorder) : IFunctionIndexResolver
{
    public OptionalFunctionIndex ManagedThrowFunction => inner.ManagedThrowFunction;

    public int Resolve(EntityKey method) => inner.Resolve(method);

    public int Resolve(string method) => inner.Resolve(method);

    public int Resolve(MethodInstanceModel method) => inner.Resolve(method);

    public int Resolve(InteropImportKey import) => inner.Resolve(import);

    public ProgramNumber Resolve(FunctionAddress address)
    {
        var slot = inner.Resolve(address);
        recorder.Record(UnitQueryKind.FunctionAddress, UnitTargetKeys.FunctionAddress(address.Method),
            UnitTargetAnswers.FunctionAddress(slot), new UnitLookup<int>(true, slot.Value));
        return slot;
    }
}
