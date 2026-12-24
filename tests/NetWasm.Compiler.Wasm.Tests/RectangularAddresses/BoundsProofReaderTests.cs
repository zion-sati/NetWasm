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

// A method's bounds proof is read for an instruction only when it describes exactly this method and the instruction is one of its own.
public sealed class BoundsProofReaderTests
{
    private readonly BoundsProofReader _reader = new();

    [Fact]
    public void ReadsNoProofWhenTheMethodHasNone() =>
        Assert.Null(_reader.Read(Request()));

    [Fact]
    public void ReadsTheProofThatDescribesTheMethodAndContainsTheInstruction()
    {
        var request = WithNonNullProof(Request(), stale: false);

        Assert.Same(request.Header.ArrayBoundsProof, _reader.Read(request));
    }

    [Fact]
    public void ReadsNoProofThatDescribesAnotherSnapshotOfTheMethod() =>
        Assert.Null(_reader.Read(WithNonNullProof(Request(), stale: true)));

    [Fact]
    public void ReadsNoProofThatDoesNotContainTheInstruction()
    {
        var request = Request();
        var header = request.Header with { Instructions = [I(5, CilOperation.Nop)] };
        header = header with { ArrayBoundsProof = new(header.Instructions, header.Locals, header.LocalSignatureTypes, []) };

        Assert.Null(_reader.Read(request with { Header = header }));
    }
}
