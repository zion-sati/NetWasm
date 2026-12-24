// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class WitCoreBindingInventoryReaderTests
{
    private readonly WitCoreBindingInventoryReader _reader = new();

    [Fact]
    public void CountsAnExportedResourcesImportsWithTheExports()
    {
        var inventory = _reader.Read("""
            (module
              (import "cm32p2|host" "log" (func))
              (import "cm32p2|host" "read" (func))
              (import "cm32p2|_ex_objects" "widget_new" (func))
              (import "cm32p2" "root" (func))
              (import "cm32p2|_ex_" "nameless" (func))
              (import "env" "other" (func))
              (export "cm32p2|objects|widget_dtor" (func 0))
              (export "memory" (memory 0))
            )
            """);

        Assert.Equal(["", "host"], inventory.Imports.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["log", "read"], inventory.Imports["host"].Order(StringComparer.Ordinal));
        Assert.Equal(["root"], inventory.Imports[""]);
        Assert.Equal(["widget_dtor", "widget_new"], Assert.Single(inventory.Exports).Value.Order(StringComparer.Ordinal));
        Assert.Equal("objects", Assert.Single(inventory.Exports).Key);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData(" ", "empty")]
    [InlineData("(import \"cm32p2|a", "invalid")]
    [InlineData("(import \"cm32p2|a\"", "invalid")]
    [InlineData("(import \"cm32p2|a\" \"b", "invalid")]
    [InlineData("(export \"cm32p2|a|b", "invalid")]
    public void RejectsAnEmptyOrTruncatedInventory(string text, string fault)
    {
        var failure = Assert.Throws<CompilerException>(() => _reader.Read(text));

        Assert.Equal(DiagnosticCode.ComponentToolchain, failure.Diagnostic.Code);
        Assert.Contains($"{fault} WIT core binding inventory", failure.Diagnostic.Message, StringComparison.Ordinal);
    }
}
