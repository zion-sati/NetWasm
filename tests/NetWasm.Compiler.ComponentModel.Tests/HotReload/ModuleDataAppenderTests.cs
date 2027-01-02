// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class ModuleDataAppenderTests
{
    private static readonly IModuleDataAppender Appender = ModuleDataAppenderFactory.Create();
    private static readonly byte[] Memory = Section(5, Vec(Limits(1)));
    private static readonly byte[] Own = [0x00, 0x41, 0x08, 0x0b, 1, 5];

    [Fact]
    public void SegmentsFollowTheModulesOwn() => Assert.Equal(
        Module(Memory, Section(11, Vec(Own, [0x00, 0x41, 0xc0, 0x00, 0x0b, 2, 8, 9], [0x00, 0x41, 0x10, 0x0b, 0])), Custom("name", [1])),
        Appender.Append(Module(Memory, Section(11, Vec(Own)), Custom("name", [1])), [new(64, [8, 9]), new(16, [])]));

    // A 64-bit memory's segment has an i64 address.
    [Fact]
    public void AModuleWithoutDataGainsTheSection() => Assert.Equal(
        Module(Section(5, Vec([0x04, 1])), Section(11, Vec([0x00, 0x42, 0x10, 0x0b, 1, 7]))),
        Appender.Append(Module(Section(5, Vec([0x04, 1]))), [new(16, [7])]));

    [Fact]
    public void NothingToAppendLeavesTheModule()
    {
        var module = Module(Memory);

        Assert.Same(module, Appender.Append(module, []));
    }

    [Fact]
    public void AModuleItCannotExtendFailsNamingWhy()
    {
        Assert.Equal("a hot-reload build needs a module that counts no data segments", Failure(Module(Memory, Section(12, U(0)))));
        Assert.Equal("a hot-reload build needs a module with exactly one memory", Failure(Module()));

        static string Failure(byte[] module) =>
            Assert.Throws<CompilerException>(() => Appender.Append(module, [new(0, [1])])).Diagnostic.Message;
    }

    [Fact]
    public void NullsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("application", () => Appender.Append(null!, []));
        Assert.Throws<ArgumentNullException>("data", () => new ModuleDataAppender(null!));
        Assert.Throws<ArgumentNullException>("segment", () => new StaticDataWriter().Write(null!, false, new()));
        Assert.Throws<ArgumentNullException>("data", () => new StaticDataWriter().Write(new(0, []), false, null!));
    }
}
