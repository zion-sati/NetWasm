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

// A reference element takes a reference's width on the target; a value element takes its value layout's size.
public sealed class ElementSizeReaderTests
{
    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public void AReferenceElementTakesTheTargetsReferenceWidth(bool memory64, int width)
    {
        var layouts = new RecordingLayoutProvider(memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32, valueSize: 12);

        Assert.Equal(width, new ElementSizeReader(layouts, layouts).Read(ReferenceType));
    }

    [Fact]
    public void AValueElementTakesItsValueLayoutsSize()
    {
        var layouts = new RecordingLayoutProvider(valueSize: 12);

        Assert.Equal(12, new ElementSizeReader(layouts, layouts).Read(Int32Type));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var layouts = new RecordingLayoutProvider();
        Assert.Throws<ArgumentNullException>(() => new ElementSizeReader(null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new ElementSizeReader(layouts, null!));
    }
}
