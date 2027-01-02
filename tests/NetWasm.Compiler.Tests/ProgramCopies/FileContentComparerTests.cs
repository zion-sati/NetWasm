// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Tests.ProgramCopies;

public sealed class FileContentComparerTests
{
    private const int Piece = 1 << 20;
    private readonly FileContentComparer _contents = new();

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(Piece)]
    [InlineData(2 * Piece + 5)]
    public void ComparesEveryByte(int length)
    {
        var bytes = new byte[length];
        new Random(7).NextBytes(bytes);

        Assert.True(Equal(bytes, bytes));
        Assert.False(Equal(bytes, [.. bytes, 0]));
        Assert.False(Equal([.. bytes, 0], bytes));
        if (length == 0) return;
        var other = bytes.ToArray();
        other[^1] ^= 1;
        Assert.False(Equal(bytes, other));
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("first", () => _contents.Equal(null!, Stream.Null));
        Assert.Throws<ArgumentNullException>("second", () => _contents.Equal(Stream.Null, null!));
    }

    private bool Equal(byte[] first, byte[] second) => _contents.Equal(new MemoryStream(first), new MemoryStream(second));
}
