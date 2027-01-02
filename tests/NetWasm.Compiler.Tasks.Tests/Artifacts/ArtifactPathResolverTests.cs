// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Hosting.Build.Digests;

namespace NetWasm.Compiler.Tasks.Tests.Artifacts;

public sealed class ArtifactPathResolverTests : IDisposable
{
    private readonly ArtifactPathResolver _paths = new();
    private readonly string _root;

    // The temporary directory may itself be reached through a link, so the expected paths start from its target.
    public ArtifactPathResolverTests()
    {
        _root = _paths.Resolve(Directory.CreateTempSubdirectory("netwasm-artifact-path-").FullName);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void APathWithoutLinksIsItsFullPath()
    {
        Assert.Equal(Path.Combine(_root, "missing", "app.wasm"), _paths.Resolve(Path.Combine(_root, "a", "..", "missing", "app.wasm")));
        Assert.Equal(Path.Combine(_root, "app.wasm"), _paths.Resolve("app.wasm", _root));
        Assert.Equal(_paths.Resolve(Path.Combine(Environment.CurrentDirectory, "app.wasm")), _paths.Resolve("app.wasm"));
    }

    [Fact]
    public void FollowsLinksToDirectoriesAndFiles()
    {
        var target = Directory.CreateDirectory(Path.Combine(_root, "target")).FullName;
        File.WriteAllText(Path.Combine(target, "real.wasm"), "");
        // One link names its target through another, by a relative path.
        Directory.CreateSymbolicLink(Path.Combine(_root, "first"), target);
        Directory.CreateSymbolicLink(Path.Combine(_root, "second"), "first");
        File.CreateSymbolicLink(Path.Combine(target, "link.wasm"), "real.wasm");

        Assert.Equal(Path.Combine(target, "real.wasm"), _paths.Resolve(Path.Combine(_root, "second", "link.wasm")));
        Assert.Equal(Path.Combine(target, "missing"), _paths.Resolve(Path.Combine(_root, "second", "missing")));
    }

    [Fact]
    public void ACycleOfLinksEnds()
    {
        File.CreateSymbolicLink(Path.Combine(_root, "a"), "b");
        File.CreateSymbolicLink(Path.Combine(_root, "b"), "a");

        Assert.StartsWith(_root, _paths.Resolve(Path.Combine(_root, "a")), StringComparison.Ordinal);
    }

    [Fact]
    public void ItsUsersNeedIt()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactManifestBuilder(new FileDigestReader(), null!));
        Assert.Throws<ArgumentNullException>(() => new NetWasm.Compiler.Tasks.MsBuild.CompilerArtifactManifestTaskRequestBuilder(null!));
    }
}
