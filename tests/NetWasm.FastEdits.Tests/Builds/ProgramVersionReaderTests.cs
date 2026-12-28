// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Builds;

public sealed class ProgramVersionReaderTests
{
    // The program compares the id with its own.
    [Fact]
    public void AFileHasTheIdThatTheProgramHasOnceItRuns()
    {
        Assert.Equal(SessionNote.ThisProgram, new ProgramVersionReader().Read(typeof(SessionNote).Assembly.Location));
        Assert.NotEqual(SessionNote.ThisProgram, new ProgramVersionReader().Read(typeof(ProgramVersionReaderTests).Assembly.Location));
    }

    [Fact]
    public void NeedsAPath() => Assert.Throws<ArgumentException>("path", static () => new ProgramVersionReader().Read(""));
}
