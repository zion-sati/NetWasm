// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text;
using NetWasm.Runtime.Pack.Materialization;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeIndirectCallRedirectorTests
{
    private const byte I32 = 0x7f, F64 = 0x7c;
    private const byte End = 0x0b, CallIndirect = 0x11, ReturnCallIndirect = 0x13;

    // Function 0 is imported; 1 is the trampoline, 2 the native code.
    private static readonly byte[] Types = Section(1, 3, 0x60, 2, I32, I32, 1, I32, 0x60, 1, I32, 1, I32, 0x60, 1, F64, 0);
    private static readonly byte[] Imports = Section(2, [2, .. Import("env", "f"), 0, 1, .. Import("env", "t"), 1, 0x70, 0, 1]);
    private static readonly byte[] Functions = Section(3, 2, 0, 1);

    private readonly IRuntimeIndirectCallRedirector _redirector =
        Assert.IsAssignableFrom<IRuntimeIndirectCallRedirector>(new RuntimeIndirectCallRedirector());

    // The call keeps the instruction's eleven bytes, so everything after it stays where it was.
    [Theory]
    [InlineData(CallIndirect, (byte)0x10)]
    [InlineData(ReturnCallIndirect, (byte)0x12)]
    public void ACallWithTheTrampolinesSignatureCallsTheTrampoline(byte indirect, byte direct)
    {
        var own = Padded(CallIndirect, 1, 0);

        var redirected = _redirector.Redirect(Module(Body(own), Body(Padded(indirect, 1, 0))), ["ask"]);

        Assert.Equal(Module(Body(own), Body([direct, 0x81, 0x80, 0x80, 0x80, 0, 1, 1, 1, 1, 1])), redirected);
    }

    [Theory]
    [InlineData(2u, 0u)]
    [InlineData(0u, 0u)]
    [InlineData(1u, 1u)]
    public void AnotherSignatureOrTableStays(uint type, uint table)
    {
        var module = Module(Body(Padded(CallIndirect, 1, 0)), Body(Padded(CallIndirect, type, table)));

        Assert.Equal(module, _redirector.Redirect(module, ["ask"]));
    }

    [Fact]
    public void AModuleWithoutImportsCountsItsOwnFunctionsFromZero()
    {
        var exports = Exports(("__indirect_function_table", 1, 0), ("ask", 0, 0));

        var redirected = _redirector.Redirect(
            Join(Types, Functions, exports, Code(Body(), Body(Padded(CallIndirect, 1, 0)))), ["ask"]);

        Assert.Equal(Join(Types, Functions, exports, Code(Body(), Body([0x10, 0x80, 0x80, 0x80, 0x80, 0, 1, 1, 1, 1, 1]))), redirected);
    }

    // Two trampolines of one signature, as an int's and a pointer's are on wasm32: both keep their own calls, and native code
    // goes to the first.
    [Fact]
    public void TrampolinesCanShareASignature()
    {
        byte[] Module(byte[] code) =>
            Join(Types, Section(3, 3, 0, 0, 1), Exports(("__indirect_function_table", 1, 0), ("ask", 0, 1), ("too", 0, 0)), code);
        var own = Body(Padded(CallIndirect, 1, 0));

        var redirected = _redirector.Redirect(Module(Code(own, own, own)), ["ask", "too"]);

        Assert.Equal(Module(Code(own, own, Body([0x10, 0x81, 0x80, 0x80, 0x80, 0, 1, 1, 1, 1, 1]))), redirected);
    }

    [Fact]
    public void NoTrampolinesLeaveTheModuleUnread()
    {
        byte[] module = [1, 2, 3];

        Assert.Equal(module, _redirector.Redirect(module, []));
        Assert.Throws<ArgumentException>(() => _redirector.Redirect(module, default));
    }

    [Fact]
    public void AnUnpaddedCallIsRejected() =>
        Rejects("did not pad", Module(Body(), Body([CallIndirect, 1, 0])));

    [Fact]
    public void AModuleThatDoesNotFitItsTrampolinesIsRejected()
    {
        var code = Code(Body(), Body());
        var table = ("__indirect_function_table", (byte)1, (byte)0);

        Rejects("no core module header", [1, 2, 3]);
        Rejects("does not export its function table", Join(Types, Functions, Exports(("ask", 0, 0)), code));
        Rejects("does not export ask", Join(Types, Functions, Exports(table), code));
        Rejects("ask names no function", Join(Types, Functions, Exports(table, ("ask", 0, 9)), code));
        Rejects("ask takes no function pointer", Join(Section(1, 1, 0x60, 0, 0), Section(3, 1, 0), Exports(table, ("ask", 0, 0)), Code(Body())));
        Rejects("no function type", Join(Section(1, 1, 0x5f), Functions, Exports(table), code));
        Rejects("no section 10", Join(Types, Functions, Exports(table, ("ask", 0, 0))));
        Rejects("section 1 twice", Join(Types, Types));
        Rejects("typed references", () => throw Compiler.ComponentModel.Merging.WasmMergeRead.TypedReferences());
        Rejects("instruction 0xff", Module(Body(), Body([0xff])));
    }

    private void Rejects(string reason, byte[] module) => Rejects(reason, () => _redirector.Redirect(module, ["ask"]));

    private static void Rejects(string reason, Action act) =>
        Assert.Contains(reason, Assert.Throws<InvalidOperationException>(act).Message);

    private static byte[] Module(params byte[][] bodies) =>
        Join(Types, Imports, Functions, Exports(("__indirect_function_table", 1, 0), ("ask", 0, 1)), Code(bodies));

    private static byte[] Join(params byte[][] sections) => [0, 0x61, 0x73, 0x6d, 1, 0, 0, 0, .. sections.SelectMany(section => section)];

    private static byte[] Section(byte id, params byte[] payload) => [id, checked((byte)payload.Length), .. payload];

    private static byte[] Import(string module, string name) => [.. Name(module), .. Name(name)];

    private static byte[] Name(string name) => [(byte)name.Length, .. Encoding.UTF8.GetBytes(name)];

    private static byte[] Exports(params (string Name, byte Kind, byte Index)[] exports) =>
        Section(7, [(byte)exports.Length, .. exports.SelectMany(export => (byte[])[.. Name(export.Name), export.Kind, export.Index])]);

    private static byte[] Code(params byte[][] bodies) => Section(10, [(byte)bodies.Length, .. bodies.SelectMany(body => body)]);

    private static byte[] Body(params byte[] instructions) => [(byte)(instructions.Length + 2), 0, .. instructions, End];

    // As wasm-ld writes them: each index in five bytes.
    private static byte[] Padded(byte opcode, uint type, uint table) => [opcode, .. Index(type), .. Index(table)];

    private static byte[] Index(uint value) => [(byte)(value | 0x80), 0x80, 0x80, 0x80, 0];
}
