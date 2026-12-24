// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class WasmToolsCacheEntryReaderTests : CacheDirectoryTests
{
    private string Entry => Path.Combine(CacheDirectory, "ab", "entry");

    private void Write(ToolResult result, string? outputPath = null) =>
        Assert.True(new WasmToolsCacheEntryWriter().Write(Entry, result, outputPath));

    [Fact]
    public void ReadsTheResultOfAnEntryThatKeptNoOutput()
    {
        Write(new ToolResult(0, "out", "warning"));

        var entry = new WasmToolsCacheEntryReader().Read(Entry);

        Assert.Equal(new ToolResult(0, "out", "warning"), entry!.Result);
        Assert.Null(entry.Output);
    }

    [Fact]
    public void ReadsTheOutputOfAnEntryThatKeptOne()
    {
        var output = Path.Combine(Root, "out.wasm");
        File.WriteAllBytes(output, [1, 2, 3]);
        Write(new ToolResult(0, "", ""), output);

        var entry = new WasmToolsCacheEntryReader().Read(Entry);

        Assert.Equal([1, 2, 3], entry!.Output);
    }

    [Fact]
    public void ReadsNothingFromAFileThatIsNotThere() => Assert.Null(new WasmToolsCacheEntryReader().Read(Entry));

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 1, 2, 3, 4 })]
    [InlineData(new byte[] { 0x4E, 0x54, 0x57, 0x43, 0, 0, 0, 0 })]
    public void ReadsNothingFromAFileThatIsNotAnEntryOrIsCutShort(byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Entry)!);
        File.WriteAllBytes(Entry, content);

        Assert.Null(new WasmToolsCacheEntryReader().Read(Entry));
    }

    [Fact]
    public void ReadsNothingFromAnEntryWhoseOutputIsCutShort()
    {
        var output = Path.Combine(Root, "out.wasm");
        File.WriteAllBytes(output, [1, 2, 3]);
        Write(new ToolResult(0, "", ""), output);
        File.WriteAllBytes(Entry, File.ReadAllBytes(Entry)[..^2]);

        Assert.Null(new WasmToolsCacheEntryReader().Read(Entry));
    }

    [Fact]
    public void ReadsNothingFromAnEntryFollowedByMoreBytes()
    {
        Write(new ToolResult(0, "out", ""));
        File.WriteAllBytes(Entry, [.. File.ReadAllBytes(Entry), 9]);

        Assert.Null(new WasmToolsCacheEntryReader().Read(Entry));
    }

    [Fact]
    public void ReadsNothingFromAnEntryAnotherBuildHasOpenForWriting()
    {
        Write(new ToolResult(0, "out", ""));
        using var held = new FileStream(Entry, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Null(new WasmToolsCacheEntryReader().Read(Entry));
    }
}

public sealed class WasmToolsCacheEntryWriterTests : CacheDirectoryTests
{
    private string Entry => Path.Combine(CacheDirectory, "ab", "entry");

    [Fact]
    public void KeepsTheResultAndLeavesNothingElseInTheDirectory()
    {
        var kept = new WasmToolsCacheEntryWriter().Write(Entry, new ToolResult(3, "out", "err"), null);

        Assert.True(kept);
        Assert.Equal([Entry], Directory.GetFiles(CacheDirectory, "*", SearchOption.AllDirectories));
        Assert.Equal(new ToolResult(3, "out", "err"), new WasmToolsCacheEntryReader().Read(Entry)!.Result);
    }

    [Fact]
    public void KeepsTheBytesOfTheOutputFileTheCommandWrote()
    {
        var output = Path.Combine(Root, "out.wasm");
        File.WriteAllBytes(output, [7, 8]);

        new WasmToolsCacheEntryWriter().Write(Entry, new ToolResult(0, "", ""), output);

        Assert.Equal([7, 8], new WasmToolsCacheEntryReader().Read(Entry)!.Output);
    }

    [Fact]
    public void ReplacesAnEntryThatIsThere()
    {
        var writer = new WasmToolsCacheEntryWriter();
        writer.Write(Entry, new ToolResult(0, "first", ""), null);

        var kept = writer.Write(Entry, new ToolResult(0, "second", ""), null);

        Assert.True(kept);
        Assert.Equal("second", new WasmToolsCacheEntryReader().Read(Entry)!.Result.StandardOutput);
    }

    [Fact]
    public void KeepsNothingWhenTheOutputFileIsNotThere()
    {
        var kept = new WasmToolsCacheEntryWriter().Write(Entry, new ToolResult(0, "", ""), Path.Combine(Root, "missing.wasm"));

        Assert.False(kept);
        Assert.False(File.Exists(Entry));
    }

    [Fact]
    public void KeepsNothingWhenTheDirectoryCannotBeMade()
    {
        var blocker = Input("blocker", "not a directory");

        var kept = new WasmToolsCacheEntryWriter().Write(Path.Combine(blocker, "ab", "entry"), new ToolResult(0, "", ""), null);

        Assert.False(kept);
    }
}
