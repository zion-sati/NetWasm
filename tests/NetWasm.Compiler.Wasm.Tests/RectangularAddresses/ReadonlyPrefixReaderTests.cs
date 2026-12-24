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

// An instruction has a readonly prefix when the one before it, in the method, is readonly.
public sealed class ReadonlyPrefixReaderTests
{
    private readonly ReadonlyPrefixReader _reader = new();

    [Theory]
    [InlineData(CilOperation.Readonly, true)]
    [InlineData(CilOperation.Nop, false)]
    public void ReadsWhetherTheInstructionBeforeIsReadonly(CilOperation before, bool prefixed)
    {
        var request = Request();
        var header = request.Header with { Instructions = [I(-2, CilOperation.Nop), I(-1, before), request.Instruction] };

        Assert.Equal(prefixed, _reader.Read(request with { Header = header }));
    }

    [Fact]
    public void AFirstInstructionHasNoPrefix()
    {
        var request = Request();
        var header = request.Header with { Instructions = [request.Instruction, I(1, CilOperation.Nop)] };

        Assert.False(_reader.Read(request with { Header = header }));
    }

    [Fact]
    public void AnInstructionOutsideTheMethodHasNoPrefix()
    {
        var request = Request();
        var header = request.Header with { Instructions = [I(-2, CilOperation.Nop), I(-1, CilOperation.Readonly)] };

        Assert.False(_reader.Read(request with { Header = header }));
    }
}
