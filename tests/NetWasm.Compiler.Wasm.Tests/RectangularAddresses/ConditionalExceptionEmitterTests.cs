// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// The exception is thrown inside an if, so it runs only when the condition on the stack is true.
public sealed class ConditionalExceptionEmitterTests
{
    [Fact]
    public void ThrowsTheExceptionInsideAnIf()
    {
        var exceptions = new MarkingExceptions();
        var writer = new RecordingInstructionWriter();

        new ConditionalExceptionEmitter(exceptions).Emit(writer, ManagedExceptionKind.IndexOutOfRange, OptionalFunctionIndex.At(7));

        Assert.Equal(
            [
                WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)),
                Throw(ManagedExceptionKind.IndexOutOfRange),
                Op(WasmOpcodes.End),
            ],
            Written(writer));
        Assert.Equal([(ManagedExceptionKind.IndexOutOfRange, OptionalFunctionIndex.At(7))], exceptions.Thrown);
    }

    [Fact]
    public void RequiresTheExceptionEmitter() =>
        Assert.Throws<ArgumentNullException>(() => new ConditionalExceptionEmitter(null!));
}
