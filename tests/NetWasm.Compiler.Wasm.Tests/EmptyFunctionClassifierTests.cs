// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class EmptyFunctionClassifierTests
{
    [Theory]
    [InlineData(new byte[] { 0, WasmOpcodes.End }, true)]
    [InlineData(new byte[] { 0, WasmOpcodes.Return, WasmOpcodes.End }, true)]
    [InlineData(new byte[] { 0, WasmOpcodes.Unreachable, WasmOpcodes.End }, false)]
    [InlineData(new byte[] { 0, WasmOpcodes.Call, 3, WasmOpcodes.End }, false)]
    [InlineData(new byte[] { 2, 0x80, 1, 0x7f, 1, 0x7e, WasmOpcodes.Return, WasmOpcodes.Unreachable, WasmOpcodes.End }, true)]
    [InlineData(new byte[] { 1, 1, 0x7f, WasmOpcodes.LocalGet, 0, WasmOpcodes.Drop, WasmOpcodes.End }, false)]
    public void OnlyAFunctionThatReturnsAtOnceIsEmpty(byte[] body, bool empty) =>
        Assert.Equal(empty, new EmptyFunctionClassifier().IsEmpty(new("method", WasmFunctionType.Create(CliValueKind.Void), body)));

    [Fact]
    public void NeedsAFunction() => Assert.Throws<ArgumentNullException>(() => new EmptyFunctionClassifier().IsEmpty(null!));
}
