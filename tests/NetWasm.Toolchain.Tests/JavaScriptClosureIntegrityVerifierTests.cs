// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Resolution;

namespace NetWasm.Toolchain.Tests;

public sealed class JavaScriptClosureIntegrityVerifierTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-closure-").FullName;
    private readonly RecordingContainment _containment = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AcceptsExactlyTheVerifiedFilesAndTheClosuresOwnMetadata()
    {
        var closures = Verifier(["a.js", "lib/b.js"], ["a.js", "lib/b.js", "integrity.json", "package-lock.json",
            "notices.json", "closure-pack-items.props", "closure-policy.json"]);

        closures.Verify(_root, "tools/integrity.json", allowBundleCommand: false, allowJcoPatchProvenance: false);

        var manifest = Path.Combine(_root, "tools", "integrity.json");
        Assert.Equal((_root, manifest), Assert.Single(_containment.Checked));
    }

    [Theory]
    [InlineData("netwasm-bundle.mjs", true, false)]
    [InlineData("patch-provenance.json", false, true)]
    public void AllowsOneOptionalFileOnlyWhenAsked(string file, bool bundle, bool patch)
    {
        var closures = Verifier(["a.js"], ["a.js", file]);

        closures.Verify(_root, "tools/integrity.json", bundle, patch);
        Assert.Throws<InvalidDataException>(() => closures.Verify(_root, "tools/integrity.json", !bundle, !patch));
    }

    [Theory]
    [InlineData("a.js,b.js", "a.js")]
    [InlineData("a.js", "a.js,b.js")]
    public void RejectsAnInventoryThatDiffers(string listed, string found) =>
        Assert.Contains("exact closure inventory", Assert.Throws<InvalidDataException>(() =>
            Verifier(listed.Split(','), found.Split(',')).Verify(_root, "tools/integrity.json", false, false)).Message);

    [Fact]
    public void ReadsAManifestOfTheSupportedSchema()
    {
        var reader = new JavaScriptClosureManifestReader();
        var path = Write("m.json", """{"schemaVersion":"1","files":[{"path":"a.js","sha256":"00"}]}""");

        Assert.Equal("a.js", Assert.Single(reader.Read(path).Files).Path);
        Assert.Throws<ToolchainAssetMissingException>(() => reader.Read(path + ".missing"));
        foreach (var text in new[] { "null", "{", """{"schemaVersion":"2","files":[]}""",
            """{"schemaVersion":"1","files":[]}""", """{"schemaVersion":"1"}""" })
        {
            Assert.Throws<InvalidDataException>(() => reader.Read(Write("m.json", text)));
        }
    }

    [Fact]
    public void VerifiesEachEntrysPathAndDigest()
    {
        var verifier = new JavaScriptClosureEntryVerifier(_containment);
        var file = Write("lib/a.js", "text");
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("text")));

        Assert.Equal(["lib/a.js"], verifier.Verify(_root, [Entry("lib/a.js", digest.ToLowerInvariant())]));
        Assert.Equal((_root, file), Assert.Single(_containment.Checked));
        AssertFault("separators", Entry("lib\\a.js", digest));
        AssertFault("duplicate path", Entry("lib/a.js", digest), Entry("lib/a.js", digest));
        AssertFault("alias", Entry("lib/a.js", digest), Entry("lib/A.js", digest));
        AssertFault("digest mismatch", Entry("lib/a.js", new string('0', 64)));
        Assert.Throws<ToolchainAssetMissingException>(() => verifier.Verify(_root, [Entry("lib/b.js", digest)]));
        Assert.Throws<ArgumentNullException>(() => verifier.Verify(_root, [null!]));
        Assert.Throws<ArgumentException>(() => verifier.Verify(_root, [Entry(" ", digest)]));
        Assert.Throws<ArgumentException>(() => verifier.Verify(_root, [Entry("lib/a.js", " ")]));

        void AssertFault(string text, params ImmutableArray<JcoClosureIntegrityEntry> entries) =>
            Assert.Contains(text, Assert.Throws<InvalidDataException>(() => verifier.Verify(_root, entries)).Message);
    }

    [Fact]
    public void ListsNestedFilesAndRejectsLinks()
    {
        var lister = new JavaScriptClosureFileLister();
        string[] files = [Write("a.js", ""), Write("lib/b.js", "")];

        Assert.Equal(files, lister.List(_root).Order(StringComparer.Ordinal));

        var link = Path.Combine(_root, "lib", "c.js");
        File.CreateSymbolicLink(link, files[0]);
        Assert.Contains("reparse file", Assert.Throws<InvalidDataException>(() => lister.List(_root).Count()).Message);
        File.Delete(link);
        Directory.CreateSymbolicLink(link, Path.Combine(_root, "lib"));
        Assert.Contains("reparse directory", Assert.Throws<InvalidDataException>(() => lister.List(_root).Count()).Message);
    }

    [Fact]
    public void FollowsLinksBeforeItChecksContainment()
    {
        var checker = new PhysicalContainmentChecker();
        var inside = Write("closure/a.js", "");
        var outside = Write("other/b.js", "");
        var root = Path.Combine(_root, "closure");
        var link = Path.Combine(root, "b.js");
        File.CreateSymbolicLink(link, outside);

        checker.Check(root, inside);
        checker.Check(root, Path.Combine(root, "missing.js"));
        Assert.Throws<InvalidDataException>(() => checker.Check(root, link));
        Assert.Throws<InvalidDataException>(() => checker.Check(root, root));
        Assert.Throws<InvalidDataException>(() => checker.Check(root, _root));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var manifests = new JavaScriptClosureManifestReader();
        var entries = new JavaScriptClosureEntryVerifier(_containment);
        var files = new JavaScriptClosureFileLister();
        Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptClosureIntegrityVerifier(null!, _containment, entries, files));
        Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptClosureIntegrityVerifier(manifests, null!, entries, files));
        Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptClosureIntegrityVerifier(manifests, _containment, null!, files));
        Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptClosureIntegrityVerifier(manifests, _containment, entries, null!));
        Assert.Throws<ArgumentNullException>(() => new JavaScriptClosureEntryVerifier(null!));
        Assert.Throws<ArgumentNullException>(() => new JcoClosureIntegrityVerifier(null!));
        Assert.Throws<ArgumentNullException>(() => new HostingBundleClosureIntegrityVerifier(null!));
    }

    private JavaScriptClosureIntegrityVerifier Verifier(string[] listed, string[] found)
    {
        var closure = Path.Combine(_root, "tools");
        return new(
            new FixedManifest(), _containment, new FixedEntries(closure, listed),
            new FixedFiles(closure, [.. found.Select(file => Path.Combine(closure, file))]));
    }

    private string Write(string relative, string text)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static JcoClosureIntegrityEntry Entry(string path, string digest) => new() { Path = path, Sha256 = digest };

    private static readonly JcoClosureIntegrityManifest Manifest =
        new() { SchemaVersion = "1", Files = [Entry("listed", "00")] };

    private sealed class RecordingContainment : IPhysicalContainmentChecker
    {
        public List<(string Root, string Candidate)> Checked { get; } = [];

        public void Check(string root, string candidate) => Checked.Add((root, candidate));
    }

    private sealed class FixedManifest : IJavaScriptClosureManifestReader
    {
        public JcoClosureIntegrityManifest Read(string path) => Manifest;
    }

    private sealed class FixedEntries(string closure, string[] paths) : IJavaScriptClosureEntryVerifier
    {
        public IReadOnlySet<string> Verify(string closureRoot, ImmutableArray<JcoClosureIntegrityEntry> entries)
        {
            Assert.Equal(closure, closureRoot);
            Assert.Equal(Manifest.Files, entries);
            return paths.ToHashSet(StringComparer.Ordinal);
        }
    }

    private sealed class FixedFiles(string closure, string[] files) : IJavaScriptClosureFileLister
    {
        public IEnumerable<string> List(string root)
        {
            Assert.Equal(closure, root);
            return files;
        }
    }
}
