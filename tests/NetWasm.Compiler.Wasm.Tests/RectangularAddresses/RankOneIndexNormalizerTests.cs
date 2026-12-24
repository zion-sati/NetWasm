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

// A rank one array may be an SZARRAY or a true rank one ARRAY, so its lower bound is the runtime's answer.
public sealed class RankOneIndexNormalizerTests
{
    [Fact]
    public void SubtractsTheLowerBoundTheRuntimeReports()
    {
        var imports = new FakeImports(55);
        var writer = new RecordingInstructionWriter();

        new RankOneIndexNormalizer(imports).Emit(writer, 10, 11);

        Assert.Equal(
            [
                Get(11),
                Get(10),
                I32(0),
                WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(55)),
                Op(WasmOpcodes.I32Subtract),
                Set(11),
            ],
            Written(writer));
        Assert.Equal([RuntimeImportSymbol.ArrayGetLowerBound], imports.Symbols);
    }

    [Fact]
    public void RequiresTheRuntimeImports() =>
        Assert.Throws<ArgumentNullException>(() => new RankOneIndexNormalizer(null!));
}
