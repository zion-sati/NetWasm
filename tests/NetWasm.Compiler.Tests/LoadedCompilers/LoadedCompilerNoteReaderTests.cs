// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class LoadedCompilerNoteReaderTests : IDisposable
{
    private const string Name = "0123456789abcdef0123456789abcdef";
    private const string Process = "{\"Id\":7,\"Started\":\"2026-12-27T00:00:00Z\",\"Program\":\"/tools/nwc\"}";
    private readonly string _path = Path.Combine(Path.GetTempPath(), "note-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void ReadsTheProjectsLoadedCompiler() => Assert.Equal(
        new LoadedCompilerNote(Name, new(7, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc), "/tools/nwc")),
        Read($"{{\"Name\":\"{Name}\",\"Process\":{Process}}}"));

    // Its name becomes the path of a file to delete, and its process one to end.
    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"Name\":\"0123456789abcdef0123456789abcdef\",\"Process\":{\"Id\":7,")]
    [InlineData("{\"Name\":\"0123456789abcdef0123456789abcdef\"}")]
    [InlineData("{\"Name\":\"0123456789abcdef0123456789abcdef\",\"Process\":{\"Id\":7,\"Started\":null,\"Program\":\"/tools/nwc\"}}")]
    [InlineData("{\"Name\":\"../../../../../../../../../homes\",\"Process\":{\"Id\":7,\"Started\":\"2026-12-27T00:00:00Z\",\"Program\":\"/tools/nwc\"}}")]
    [InlineData("{\"Name\":\"0123456789ABCDEF0123456789ABCDEF\",\"Process\":{\"Id\":7,\"Started\":\"2026-12-27T00:00:00Z\",\"Program\":\"/tools/nwc\"}}")]
    [InlineData("{\"Name\":\"0123456789abcdef0123456789abcde\",\"Process\":{\"Id\":7,\"Started\":\"2026-12-27T00:00:00Z\",\"Program\":\"/tools/nwc\"}}")]
    [InlineData("{\"Name\":\"0123456789abcdef0123456789abcdef\",\"Process\":{\"Id\":0,\"Started\":\"2026-12-27T00:00:00Z\",\"Program\":\"/tools/nwc\"}}")]
    [InlineData("{\"Name\":\"0123456789abcdef0123456789abcdef\",\"Process\":{\"Id\":7,\"Started\":\"2026-12-27T00:00:00Z\",\"Program\":\"\"}}")]
    public void ADamagedFileNamesNone(string content) => Assert.Null(Read(content));

    [Fact]
    public void ALongFileNamesNone()
    {
        var note = $"{{\"Name\":\"{Name}\",\"Process\":{Process}}}";

        Assert.NotNull(Read(note.PadRight(4096)));
        Assert.Null(Read(note.PadRight(4097)));
    }

    [Fact]
    public void NoFileNamesNone()
    {
        Assert.Null(RunningProcesses.Notes.Read(_path));
        Assert.Null(RunningProcesses.Notes.Read(Path.Combine(_path, "absent", "file")));
        Assert.Throws<ArgumentException>("path", () => RunningProcesses.Notes.Read(""));
        Assert.Throws<ArgumentNullException>("files", () => new LoadedCompilerNoteReader(null!));
    }

    public void Dispose() => File.Delete(_path);

    private LoadedCompilerNote? Read(string content)
    {
        File.WriteAllText(_path, content);
        return RunningProcesses.Notes.Read(_path);
    }
}
