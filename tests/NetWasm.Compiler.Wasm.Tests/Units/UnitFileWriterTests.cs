// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitFileWriterTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("netwasm-unit-file-").FullName;
    private readonly UnitFileWriter _writer = new();

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void TheNewBytesReplaceTheOldOnesOnlyOnceTheyAreAllWritten()
    {
        var path = Path.Combine(_directory, "units.manifest");
        File.WriteAllBytes(path, [1]);

        _writer.Write(path, stream =>
        {
            stream.Write([2, 3]);
            stream.Flush();
            Assert.Equal([1], File.ReadAllBytes(path));
        });

        Assert.Equal([2, 3], File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(_directory));
    }

    [Fact]
    public void AFailedWriteLeavesTheOldFile()
    {
        var path = Path.Combine(_directory, "units.manifest");
        File.WriteAllBytes(path, [1]);

        Assert.Throws<InvalidOperationException>(() => _writer.Write(path, _ => throw new InvalidOperationException()));

        Assert.Equal([1], File.ReadAllBytes(path));
    }
}
