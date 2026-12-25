// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedModuleWriterTests
{
    // A module of no sections but a code section of one empty function.
    private static readonly byte[] Module = [0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 10, 4, 1, 2, 0, 11];

    [Fact]
    public void WritesBodiesThenFunctionsThenData()
    {
        var added = new AppendedModuleFunction([1], [2]);
        var data = new DataSegment(8, [3]);
        var appender = new Appender();

        var written = new EditedModuleWriter(appender, appender).Write(Module,
            new(new Dictionary<int, byte[]> { [0] = [0, 1, 11] }, new([], [data])) { Appended = [added] });

        Assert.Equal([.. Module[..9], 5, 1, 3, 0, 1, 11, 0xF, 0xD], written);
        Assert.Equal(added, Assert.Single(appender.Functions));
        Assert.Equal(data, Assert.Single(appender.Data));
    }

    [Fact]
    public void AModuleThatCannotBePatchedGivesNone()
    {
        var appender = new Appender();

        Assert.Null(new EditedModuleWriter(appender, appender).Write([0], new(new Dictionary<int, byte[]> { [0] = [0] }, new([], []))));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var appender = new Appender();
        var writer = new EditedModuleWriter(appender, appender);

        Assert.Throws<ArgumentNullException>("module", () => writer.Write(null!, new(new Dictionary<int, byte[]>(), new([], []))));
        Assert.Throws<ArgumentNullException>("patch", () => writer.Write(Module, null!));
        Assert.Throws<ArgumentNullException>("functions", () => new EditedModuleWriter(null!, appender));
        Assert.Throws<ArgumentNullException>("data", () => new EditedModuleWriter(appender, null!));
    }

    // Each appends a byte of its own.
    private sealed class Appender : IModuleFunctionAppender, IModuleDataAppender
    {
        public ImmutableArray<AppendedModuleFunction> Functions { get; private set; }

        public ImmutableArray<DataSegment> Data { get; private set; }

        public byte[] Append(byte[] application, ImmutableArray<AppendedModuleFunction> functions)
        {
            Functions = functions;
            return [.. application, 0xF];
        }

        public byte[] Append(byte[] application, ImmutableArray<DataSegment> segments)
        {
            Data = segments;
            return [.. application, 0xD];
        }
    }
}
