// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// Where it marks, it writes a drop in the place of a static constructor's check, and keeps what was asked. Otherwise no class has one.
internal sealed class MarkingStaticInitialization(bool marks = false) : IStaticInitializationEmitter
{
    public StaticInitializationEmissionRequest? Request { get; private set; }

    public void Emit(StaticInitializationEmissionRequest request, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        if (!marks) return;
        Assert.Null(Request);
        Request = request;
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
    }

    // It stands right before the arguments and the call of the method, with the program's guards.
    public void AssertStandsBefore(ReadOnlySpan<byte> argumentsAndCall, byte[] body, EntityKey type, StaticInitializerGuard guard)
    {
        Assert.True(body.AsSpan().IndexOf([WasmOpcodes.Drop, .. argumentsAndCall]) >= 0, Convert.ToHexString(body));
        Assert.Equal((type, null, true), (Request!.TypeDefinition, Request.DeclaringType, Request.IsMethodInvocation));
        Assert.True(Request.Guards.TryGetValue("guard", out var found));
        Assert.Same(guard, found);
    }
}
