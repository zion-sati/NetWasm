// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Raw;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class ModuleBuildSectionTests : IDisposable
{
    private static readonly byte[] Empty = [0, 97, 115, 109, 1, 0, 0, 0];
    private readonly string _directory = Directory.CreateTempSubdirectory("netwasm-build-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void TheModuleAndItsPiecesHaveOneId()
    {
        var ids = Ids("main", "editor", "reports");
        Assert.Matches("^[0-9a-f]{32}$", ids[0]);
        Assert.Equal(3, ids.Length);
        Assert.Single(ids.ToHashSet());
        Assert.Equal(ids, Ids("main", "editor", "reports"));
    }

    [Fact]
    public void AChangeInAnyFileChangesTheId()
    {
        Assert.Equal(4, new HashSet<string>
        {
            Ids("main", "editor")[0], Ids("other", "editor")[0], Ids("main", "other")[0], Ids("main", "editor", "reports")[0],
        }.Count);
    }

    [Fact]
    public void AnEarlierIdIsReplaced()
    {
        ImmutableArray<string> paths = [Write(0, "main"), Write(1, "editor")];
        var writer = new ModuleBuildSectionWriter();
        writer.Write(paths[0], paths[1..]);
        var first = paths.Select(File.ReadAllBytes).ToArray();
        writer.Write(paths[0], paths[1..]);
        Assert.Equal(first, paths.Select(File.ReadAllBytes));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var writer = new ModuleBuildSectionWriter();
        Assert.Throws<ArgumentException>("modulePath", () => writer.Write(" ", []));
        Assert.Throws<ArgumentException>("piecePaths", () => writer.Write("main.wasm", default));
    }

    private string[] Ids(params string[] contents)
    {
        var paths = contents.Select((content, index) => Write(index, content)).ToImmutableArray();
        new ModuleBuildSectionWriter().Write(paths[0], paths[1..]);
        return [.. paths.Select(path => Encoding.UTF8.GetString(
            WasmCustomSections.Find(File.ReadAllBytes(path), ModuleBuildSectionWriter.SectionName)!))];
    }

    // A module that differs from others by a custom section's contents.
    private string Write(int index, string content)
    {
        var path = Path.Combine(_directory, $"{index}.wasm");
        File.WriteAllBytes(path, WasmCustomSections.Replace(Empty, _ => false, [new("content", Encoding.UTF8.GetBytes(content))]));
        return path;
    }
}
