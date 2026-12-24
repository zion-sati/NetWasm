// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class WasmFunctionImportReaderTests
{
    private static readonly byte[] Header = [0, (byte)'a', (byte)'s', (byte)'m', 1, 0, 0, 0];
    private readonly WasmFunctionImportReader _reader = new();

    [Fact]
    public void ReadsAFunctionImport()
    {
        byte[] module =
        [
            .. Header, 1, 6, 1, 0x60, 1, 0x7F, 1, 0x7E, // (type (func (param i32) (result i64)))
            2, 7, 1, 1, (byte)'m', 1, (byte)'f', 0, 0, // (import "m" "f" (func (type 0)))
        ];

        var import = Assert.Single(_reader.Read(module)!.Value);

        Assert.Equal(("m", "f"), (import.Identity.Module, import.Identity.Name));
    }

    [Fact]
    public void HasNoAnswerForATypeFormItDoesNotModel() =>
        Assert.Null(_reader.Read([.. Header, 1, 2, 1, 0x5F]));

    [Fact]
    public void RejectsAMissingModuleAndOneThatIsNone()
    {
        Assert.Throws<ArgumentNullException>(() => { _reader.Read(null!); });
        Assert.Throws<CompilerException>(() => { _reader.Read([1, 2, 3]); });
    }
}
