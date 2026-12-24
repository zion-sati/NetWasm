// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// A loop version's marks are calls of InBoundsIndex.Of (the index, then the array) and NonZeroAddress.Of (the
// address); any other call, intrinsic or not, and any other instruction is none.
public sealed class VersionMarkReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("Marks");

    [Theory]
    [InlineData(RuntimeIntrinsic.InBoundsIndex, CilOperation.Call, 2)]
    [InlineData(RuntimeIntrinsic.NonZeroAddress, CilOperation.Call, 1)]
    [InlineData(RuntimeIntrinsic.UnsafeAdd, CilOperation.Call, 0)]
    [InlineData(RuntimeIntrinsic.InBoundsIndex, CilOperation.CallVirtual, 0)]
    public void ReadsHowManyArgumentsAMarkTakes(RuntimeIntrinsic intrinsic, CilOperation operation, int arguments)
    {
        var key = new EntityKey(Assembly, 0x06000001);

        var read = new VersionMarkReader(new OneIntrinsic(key, intrinsic)).Read(new CilInstruction(0, 5, operation, new CilOperand.Entity(key)));

        Assert.Equal(arguments, read);
    }

    [Fact]
    public void ACallOfNoIntrinsicIsNoMark()
    {
        var read = new VersionMarkReader(new OneIntrinsic(new EntityKey(Assembly, 0x06000001), RuntimeIntrinsic.InBoundsIndex))
            .Read(new CilInstruction(0, 5, CilOperation.Call, new CilOperand.Entity(new EntityKey(Assembly, 0x06000002))));

        Assert.Equal(0, read);
    }

    [Fact]
    public void MissingInputFails()
    {
        Assert.Throws<ArgumentNullException>(() => new VersionMarkReader(null!));
        Assert.Throws<ArgumentNullException>(() => new VersionMarkReader(new OneIntrinsic(new EntityKey(Assembly, 0x06000001), RuntimeIntrinsic.InBoundsIndex)).Read(null!));
    }

    private sealed class OneIntrinsic(EntityKey key, RuntimeIntrinsic value) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = value;
            return method == key;
        }
    }
}
