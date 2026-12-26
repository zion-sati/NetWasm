// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class ModuleFunctionAppenderTests
{
    private static readonly IModuleFunctionAppender Appender = ModuleFunctionAppenderFactory.Create();
    private static readonly byte[] Nothing = [0x60, 0, 0];
    private static readonly byte[] TakesI32 = [0x60, 1, 0x7f, 0];
    private static readonly byte[] GivesI64 = [0x60, 0, 1, 0x7e];

    // A type the module has is used again, one it lacks is added once, and everything else keeps its bytes.
    [Fact]
    public void FunctionsFollowTheModulesOwn() => Assert.Equal(
        Module(Section(1, Vec(Nothing, TakesI32, GivesI64)), Section(3, Vec(U(1), U(0), U(2), U(2))), Section(5, Vec(Limits(1))),
            Section(10, Vec([2, 0, 0x0b], [3, 0, 0x01, 0x0b], [4, 0, 0x42, 1, 0x0b], [4, 0, 0x42, 2, 0x0b])), Custom("name", [1])),
        Appender.Append(
            Module(Section(1, Vec(Nothing, TakesI32)), Section(3, Vec(U(1))), Section(5, Vec(Limits(1))), Section(10, Vec([2, 0, 0x0b])),
                Custom("name", [1])),
            [new(Nothing, [0, 0x01, 0x0b]), new(GivesI64, [0, 0x42, 1, 0x0b]), new([.. GivesI64], [0, 0x42, 2, 0x0b])]));

    [Fact]
    public void NothingToAppendLeavesTheModule()
    {
        var module = Module();

        Assert.Same(module, Appender.Append(module, []));
    }

    [Fact]
    public void AModuleWithoutFunctionsIsRefused() => Assert.Equal("a hot-reload build needs a module that defines functions",
        Assert.Throws<CompilerException>(() => Appender.Append(Module(), [new(Nothing, [0, 0x0b])])).Diagnostic.Message);

    [Fact]
    public void AMissingModuleIsRefused() => Assert.Throws<ArgumentNullException>("application", () => Appender.Append(null!, []));
}
