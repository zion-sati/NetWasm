// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RuntimeExceptionItemReaderTests
{
    [Fact]
    public void AnOrdinaryExceptionIsHeldWhateverNeededItSoFar()
    {
        var hasher = new ProgramItemHasher();
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001)) with
        {
            Exceptions = [new(ManagedExceptionKind.IndexOutOfRange, "System.IndexOutOfRangeException"), new(ManagedExceptionKind.JSException, "JSException"), new(ManagedExceptionKind.DispatchMiss, null)],
        };

        Assert.Equal([hasher.Hash(ProgramItemKinds.RuntimeExceptions, "1:System.IndexOutOfRangeException"), hasher.Hash(ProgramItemKinds.RuntimeExceptions, "14:")],
            new RuntimeExceptionItemReader(hasher).Read(analysis, NoSites, Program(), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new RuntimeExceptionItemReader(new ProgramItemHasher());
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));

        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(analysis, null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(analysis, NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(analysis, NoSites, Program(), null!));
        Assert.Throws<ArgumentNullException>("hasher", () => new RuntimeExceptionItemReader(null!));
    }
}
