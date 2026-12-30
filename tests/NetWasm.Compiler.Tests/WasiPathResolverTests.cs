// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices.FileSystem;
using System.Runtime.InteropServices.TimeZones;

namespace NetWasm.Compiler.Tests;

// The source of CoreLib's path resolver, compiled into this assembly.
public sealed class WasiPathResolverTests
{
    private static readonly string[] MountPoints = ["/", "/a", "/a/b", "/ab", "/c/d"];
    private static readonly string[] Paths =
        ["/", "/a", "/a/", "/a/b", "/a/b/c", "/a/bc", "/ab", "/ab/c", "/abc", "/b", "/c", "/c/d", "/c/d/e.txt", "/c/de", "/x/y"];

    [Theory]
    [InlineData("/data", "/data", ".")]
    [InlineData("/data", "/data/", ".")]
    [InlineData("/data", "/data/a.txt", "a.txt")]
    [InlineData("/data", "/data/deep/a.txt", "deep/a.txt")]
    [InlineData("/data", "/data/deep/", "deep")]
    // The mount's host resolves "..", and refuses one that leaves the directory.
    [InlineData("/data", "/data/../other/a.txt", "../other/a.txt")]
    [InlineData("/", "/", ".")]
    [InlineData("/", "//", ".")]
    [InlineData("/", "/a.txt", "a.txt")]
    [InlineData("/", "/deep/a.txt", "deep/a.txt")]
    // What a host may write for a mount point.
    [InlineData("data", "/data/a.txt", "a.txt")]
    [InlineData("/data/", "/data/a.txt", "a.txt")]
    [InlineData("./data", "/data/a.txt", "a.txt")]
    [InlineData("", "/a.txt", "a.txt")]
    [InlineData(".", "/a.txt", "a.txt")]
    public void APathInAMountIsRelativeToIt(string mount, string path, string relative) =>
        Assert.Equal((WasiPathKind.Mapped, 1, relative), Resolve([mount], path));

    [Theory]
    [InlineData("/data", "/database")]
    [InlineData("/data", "/database/a.txt")]
    [InlineData("/data", "/dat")]
    [InlineData("/data", "/Data/a.txt")]
    [InlineData("/data", "/other")]
    [InlineData("/data", "data/a.txt")]
    [InlineData("/data", "")]
    [InlineData("/", "a.txt")]
    public void APathOutsideEveryMountIsUnmapped(string mount, string path) =>
        Assert.Equal((WasiPathKind.Unmapped, 0, ""), Resolve([mount], path));

    [Theory]
    [InlineData("/")]
    [InlineData("/data")]
    [InlineData("/data/")]
    public void ADirectoryAboveAMountIsItsAncestor(string path) =>
        Assert.Equal((WasiPathKind.Ancestor, 0, ""), Resolve(["/data/files"], path));

    [Fact]
    public void WithoutMountsOnlyTheRootExists()
    {
        Assert.Equal((WasiPathKind.Ancestor, 0, ""), Resolve([], "/"));
        Assert.Equal((WasiPathKind.Unmapped, 0, ""), Resolve([], "/data"));
    }

    // Every choice of the mount points, in both orders: the longest one that holds the path takes it, wherever the host lists it.
    [Fact]
    public void TheLongestMountPointThatHoldsThePathTakesIt()
    {
        for (var chosen = 0; chosen < 1 << MountPoints.Length; chosen++)
        {
            var mounts = MountPoints.Where((_, index) => (chosen >> index & 1) != 0).ToArray();
            string[][] orders = [mounts, [.. Enumerable.Reverse(mounts)]];
            foreach (var order in orders)
                foreach (var path in Paths)
                    Assert.Equal(Expected(order, path), Resolve(order, path));
        }
    }

    [Fact]
    public void TheFirstOfTwoMountsAtOnePlaceTakesThePath() =>
        Assert.Equal((WasiPathKind.Mapped, 1, "a.txt"), Resolve(["/data", "/data/"], "/data/a.txt"));

    [Fact]
    public void TheMountsKeepTheHostsOrderAndAreReadOnce()
    {
        var host = new Host(["/a", "/a/longer", "/"]);
        var table = new WasiMountTable(host);

        Assert.Equal<IEnumerable<string>>(["/a", "/a/longer", "/"], table.Read().Select(mount => mount.Path));
        Assert.Same(table.Read(), table.Read());
        Assert.Equal(1, host.Reads);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("preopens", () => new WasiMountTable(null!));
        Assert.Throws<ArgumentNullException>("mounts", () => new WasiPathResolver(null!));
        Assert.Throws<ArgumentNullException>("path", () => new WasiPathResolver(new WasiMountTable(new Host([]))).Resolve(null!));
    }

    private static (WasiPathKind Kind, int Directory, string Relative) Expected(string[] mounts, string path)
    {
        var trimmed = path.Length > 1 ? path.TrimEnd('/') : path;
        var holder = mounts.Where(mount => mount == "/" || (trimmed + "/").StartsWith(mount + "/", StringComparison.Ordinal))
            .MaxBy(mount => mount.Length);
        if (holder is not null)
        {
            var relative = trimmed[holder.Length..].TrimStart('/');
            return (WasiPathKind.Mapped, Array.IndexOf(mounts, holder) + 1, relative.Length == 0 ? "." : relative);
        }

        var above = trimmed == "/" || mounts.Any(mount => mount.StartsWith(trimmed + "/", StringComparison.Ordinal));
        return (above ? WasiPathKind.Ancestor : WasiPathKind.Unmapped, 0, "");
    }

    // The directory handles count from 1 in the host's order.
    private static (WasiPathKind Kind, int Directory, string Relative) Resolve(string[] mounts, string path)
    {
        var resolved = new WasiPathResolver(new WasiMountTable(new Host(mounts))).Resolve(path);
        return (resolved.Kind, resolved.Directory, resolved.Relative);
    }

    private sealed class Host(string[] mounts) : IPreopenedDirectorySource
    {
        public int Reads { get; private set; }

        public PreopenedDirectory[] Read()
        {
            Reads++;
            return [.. mounts.Select((path, index) => new PreopenedDirectory(index + 1, path))];
        }
    }
}
