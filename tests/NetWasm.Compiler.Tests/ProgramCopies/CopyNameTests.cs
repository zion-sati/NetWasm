// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Tests.ProgramCopies;

public sealed class CopyNameTests
{
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", true, false)]
    [InlineData("0123456789abcdef0123456789abcdef.part", false, true)]
    [InlineData("0123456789abcdef0123456789abcdef.PART", false, false)]
    [InlineData("0123456789ABCDEF0123456789abcdef", false, false)]
    [InlineData("0123456789abcdef0123456789abcde", false, false)]
    [InlineData("0123456789abcdef0123456789abcdef0", false, false)]
    [InlineData("0123456789abcdef0123456789abcdeg.part", false, false)]
    [InlineData(".part", false, false)]
    [InlineData("", false, false)]
    public void HasOneForm(string name, bool folder, bool unfinished)
    {
        Assert.Equal((folder, unfinished), (new CopyName(name).IsFolder, new CopyName(name).IsUnfinished));
    }
}
