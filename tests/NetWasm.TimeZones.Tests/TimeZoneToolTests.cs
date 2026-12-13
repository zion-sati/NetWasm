// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NetWasm.TimeZones;

namespace NetWasm.TimeZones.Tests;

public sealed class TimeZoneToolTests
{
    [Fact]
    public void SelectionIncludesCanonicalZonesAndEveryRequiredAlias()
    {
        var canonical = Zone("Area/Canonical", 3_600);
        var second = Zone("Area/Second", 7_200);
        var catalog = new TimeZoneCatalog(
            "2026c",
            ImmutableDictionary<string, TimeZoneDefinition>.Empty
                .Add(canonical.Name, canonical)
                .Add(second.Name, second),
            ImmutableDictionary<string, string>.Empty
                .Add("Area/Alias", canonical.Name));
        var selector = As<ITimeZoneSelectionSelector>(new TimeZoneSelectionSelector());

        Assert.Equal(
            ["Area/Alias", "Area/Canonical"],
            selector.Select(catalog, ["Area/Alias"], false)
                .Select(zone => zone.Name));
        Assert.Equal(
            ["Area/Alias", "Area/Canonical", "Area/Second"],
            selector.Select(catalog, [], true).Select(zone => zone.Name));
        Assert.Throws<TimeZoneSelectionException>(() => selector.Select(catalog, [], false));
        Assert.Throws<TimeZoneSelectionException>(() => selector.Select(catalog, ["Area/Second"], true));
        Assert.Throws<TimeZoneSelectionException>(() => selector.Select(catalog, ["Missing"], false));
        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, [], true));
        Assert.Throws<ArgumentNullException>(() => selector.Select(catalog, null!, true));
    }

    [Fact]
    public void AssetManifestAndBrotliEncodersAreDeterministic()
    {
        var assets = As<ITimeZoneAssetEncoder>(new TimeZoneAssetEncoder());
        var zones = ImmutableArray.Create(
            Zone("Area/A", 1),
            Zone("Area/B", 2));

        var first = assets.Encode("2026c", zones);
        var second = assets.Encode("2026c", zones);

        Assert.Equal(first.Contents, second.Contents);
        Assert.Equal(first.Identity, second.Identity);
        Assert.Equal(
            first.Identity,
            Convert.ToHexStringLower(SHA256.HashData(first.Contents[..^32])));
        Assert.Equal(first.Contents[^32..], SHA256.HashData(first.Contents[..^32]));
        var entries = ReadEntries(first.Contents);
        Assert.Equal(["Area/A", "Area/B", "zone.tab"], entries.Select(entry => entry.Name));
        Assert.Equal(zones[0].Tzif, entries[0].Contents);
        Assert.Equal(zones[1].Tzif, entries[1].Contents);
        Assert.Equal("??\t+0000+00000\tArea/A\n??\t+0000+00000\tArea/B\n", Encoding.ASCII.GetString(entries[2].Contents));
        var withAliasAndEtc = assets.Encode("2026c", [Zone("Area/A", 1) with { Name = "Area/Alias", IsAlias = true }, Zone("Etc/UTC", 0), Zone("UTC", 0)]);
        Assert.Equal("", Encoding.ASCII.GetString(ReadEntries(withAliasAndEtc.Contents).Single(entry => entry.Name == "zone.tab").Contents));

        var compressor = As<IBrotliAssetCompressor>(new BrotliAssetCompressor());
        var compressed = compressor.Compress(first.Contents);
        using var input = new MemoryStream(compressed);
        using var stream = new BrotliStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        stream.CopyTo(output);
        Assert.Equal(first.Contents, output.ToArray());

        var manifest = new TimeZoneDeploymentManifest(
            1,
            "2026c",
            first.Identity,
            "zones.nwtz",
            first.Contents.Length,
            "zones.nwtz.br",
            compressed.Length,
            "zones.loader.mjs",
            ["Area/A", "Area/B"]);
        var manifests = As<ITimeZoneManifestEncoder>(new TimeZoneManifestEncoder());
        var manifestBytes = manifests.Encode(manifest);
        var manifestText = Encoding.UTF8.GetString(manifestBytes);
        Assert.Contains('\n', manifestText);
        Assert.DoesNotContain('\r', manifestText);
        using var document = JsonDocument.Parse(manifestBytes);
        Assert.Equal("2026c", document.RootElement.GetProperty("dataVersion").GetString());
        Assert.Throws<ArgumentNullException>(() => compressor.Compress(null!));
        Assert.Throws<ArgumentNullException>(() => manifests.Encode(null!));
        Assert.Throws<ArgumentException>(() => assets.Encode("", zones));
        Assert.Throws<ArgumentException>(() => assets.Encode("2026c", []));
        Assert.Throws<ArgumentException>(() => assets.Encode("2026c", [Zone("B", 0), Zone("A", 0)]));
        Assert.Throws<ArgumentException>(() => assets.Encode("2026c", [Zone("A", 0) with { Tzif = [1, 2, 3, 4] }]));
        Assert.Throws<ArgumentException>(() => assets.Encode("2026c", [Zone("zone.tab", 0)]));
        Assert.Throws<ArgumentException>(() => assets.Encode("2026c", [Zone("bad\nname", 0)]));
        Assert.Throws<ArgumentException>(() => assets.Encode("2026c", [Zone(new string('x', 65_536), 0)]));
    }

    [Fact]
    public void CommandLineParserRequiresExplicitPackagingChoices()
    {
        var parser = As<ITimeZoneCommandLineParser>(new TimeZoneCommandLineParser());
        var request = parser.Parse([
            "generate",
            "--source", "source",
            "--asset", "asset",
            "--brotli", "brotli",
            "--manifest", "manifest",
            "--browser-loader", "loader",
            "--zone", "Area/A",
            "--zone", "Area/B",
        ]);

        Assert.Equal(["Area/A", "Area/B"], request.Zones.ToArray());
        Assert.False(request.IncludeAll);
        Assert.True(parser.Parse([
            "generate", "--source", "s", "--asset", "a", "--brotli", "b",
            "--manifest", "m", "--browser-loader", "l", "--all",
        ]).IncludeAll);
        Assert.Throws<ArgumentNullException>(() => parser.Parse(null!));
        Assert.Throws<ArgumentException>(() => parser.Parse([]));
        Assert.Throws<ArgumentException>(() => parser.Parse(["other"]));
        Assert.Throws<ArgumentException>(() => parser.Parse(["generate", "--unknown"]));
        Assert.Throws<ArgumentException>(() => parser.Parse(["generate", "--source"]));
        Assert.Throws<ArgumentException>(() => parser.Parse([
            "generate", "--source", "s", "--asset", "a", "--brotli", "b",
            "--manifest", "m", "--browser-loader", "",
        ]));
        Assert.Throws<ArgumentException>(() => parser.Parse([
            "generate", "--source", "s", "--asset", "a", "--brotli", "b",
        ]));
    }

    [Fact]
    public void GenerationCommandWritesPayloadTransferAndManifestArtifacts()
    {
        var catalog = new TimeZoneCatalog(
            "2026c",
            ImmutableDictionary<string, TimeZoneDefinition>.Empty.Add(
                "Area/A",
                Zone("Area/A", 0)),
            ImmutableDictionary<string, string>.Empty);
        var writer = new RecordingArtifactWriter();
        var command = As<ITimeZoneGenerationCommand>(new TimeZoneGenerationCommand(
            new FixedCatalogReader(catalog),
            new TimeZoneSelectionSelector(),
            new TimeZoneAssetEncoder(),
            new BrotliAssetCompressor(),
            new TimeZoneManifestEncoder(),
            new TimeZoneBrowserLoaderEncoder(),
            writer));

        var manifest = command.Execute(new(
            "source",
            "output/zones.nwtz",
            "output/zones.nwtz.br",
            "output/zones.json",
            "output/zones.loader.mjs",
            ["Area/A"],
            false));

        Assert.Equal(4, writer.Artifacts.Count);
        Assert.Equal("zones.nwtz", manifest.AssetFile);
        Assert.Equal("zones.nwtz.br", manifest.BrotliFile);
        Assert.Equal("zones.loader.mjs", manifest.BrowserLoaderFile);
        var loader = Encoding.UTF8.GetString(
            writer.Artifacts["output/zones.loader.mjs"]);
        Assert.Contains("from \"@bytecodealliance/preview3-shim\"", loader);
        Assert.Contains("filesystem._setPreopens", loader);
        Assert.DoesNotContain("\"UTC\"", loader);
        Assert.Contains("cli._setEnv(timeZone == null ? {} : { TZ: timeZone });", loader);
        Assert.Equal(["Area/A"], manifest.Zones);
        Assert.Throws<ArgumentNullException>(() => command.Execute(null!));
    }

    [Fact]
    public void ToolApplicationReportsSuccessAndLoudFailure()
    {
        var manifest = new TimeZoneDeploymentManifest(
            1, "2026c", "identity", "a", 10, "b", 5, "loader", ["Area/A"]);
        var success = As<ITimeZoneToolApplication>(new TimeZoneToolApplication(
            new FixedCommandLineParser(),
            new FixedGenerationCommand(manifest)));
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(0, success.Run([], output, error));
        Assert.Contains("version=2026c zones=1", output.ToString());
        Assert.Equal(string.Empty, error.ToString());

        var failure = As<ITimeZoneToolApplication>(new TimeZoneToolApplication(
            new FailingCommandLineParser(),
            new FixedGenerationCommand(manifest)));
        Assert.Equal(1, failure.Run([], output, error));
        Assert.Contains("invalid options", error.ToString());
        Assert.Throws<ArgumentNullException>(() => success.Run(null!, output, error));
        Assert.Throws<ArgumentNullException>(() => success.Run([], null!, error));
        Assert.Throws<ArgumentNullException>(() => success.Run([], output, null!));
    }

    [Fact]
    public void VersionAndArtifactAdaptersUseExplicitFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var versions = As<IIanaVersionReader>(new IanaVersionReader());
            File.WriteAllText(Path.Combine(directory, "version"), "2026c\n");
            Assert.Equal("2026c", versions.Read(directory));
            File.Delete(Path.Combine(directory, "version"));
            File.WriteAllText(Path.Combine(directory, "+VERSION"), "2026d\n");
            Assert.Equal("2026d", versions.Read(directory));
            File.Delete(Path.Combine(directory, "+VERSION"));
            File.WriteAllText(Path.Combine(directory, "tzdata.zi"), "# version 2026e\n");
            Assert.Equal("2026e", versions.Read(directory));

            var writer = As<IArtifactWriter>(new ArtifactWriter());
            var artifact = Path.Combine(directory, "nested", "asset.bin");
            writer.Write(artifact, [1, 2, 3]);
            Assert.Equal([1, 2, 3], File.ReadAllBytes(artifact));
            Assert.Throws<ArgumentException>(() => writer.Write("", []));
            Assert.Throws<ArgumentNullException>(() => writer.Write(artifact, null!));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CatalogReaderIndexesTzifFilesAliasesAndIgnoresMetadata()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var area = Path.Combine(directory, "Area");
        Directory.CreateDirectory(area);
        try
        {
            File.WriteAllText(Path.Combine(directory, "version"), "2026c\n");
            var canonical = Path.Combine(area, "Canonical");
            File.WriteAllBytes(canonical, BuildTzif("UTC0"));
            File.WriteAllText(Path.Combine(directory, "zone.tab"), "metadata");
            Directory.CreateDirectory(Path.Combine(directory, "posix"));
            File.WriteAllBytes(Path.Combine(directory, "posix", "Ignored"), BuildTzif("UTC0"));
            Directory.CreateDirectory(Path.Combine(directory, "right"));
            File.WriteAllBytes(Path.Combine(directory, "right", "Ignored"), BuildTzif("UTC0"));
            foreach (var metadata in new[]
            {
                "localtime", "posixrules", "zone1970.tab", "iso3166.tab",
                "leapseconds", "leap-seconds.list",
            })
            {
                File.WriteAllText(Path.Combine(directory, metadata), "metadata");
            }
            File.WriteAllText(Path.Combine(directory, "not-a-zone"), "ordinary data");
            File.CreateSymbolicLink(
                Path.Combine(area, "Alias"),
                "Canonical");
            var reader = As<ITimeZoneCatalogReader>(new TimeZoneCatalogReader(new IanaVersionReader()));

            var catalog = reader.Read(directory);

            Assert.Equal("2026c", catalog.DataVersion);
            Assert.Equal(["Area/Canonical"], catalog.Definitions.Keys);
            Assert.Equal("Area/Canonical", catalog.Aliases["Area/Alias"]);
            Assert.Throws<ArgumentException>(() => reader.Read(""));
            Assert.Throws<DirectoryNotFoundException>(() => reader.Read(
                Path.Combine(directory, "missing")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CatalogReaderTakesAliasesFromTheCompactSourceWhenLinksWereCopied()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var area = Path.Combine(directory, "Area");
        Directory.CreateDirectory(area);
        try
        {
            File.WriteAllText(Path.Combine(directory, "version"), "2026c\n");
            File.WriteAllBytes(Path.Combine(area, "Canonical"), BuildTzif("UTC0"));
            File.WriteAllBytes(Path.Combine(area, "Copied"), BuildTzif("UTC0"));
            File.WriteAllText(Path.Combine(directory, "tzdata.zi"),
                "# version 2026c\nZ Area/Canonical 0 - UTC\nL Area/Canonical Area/Copied\nL Area/Canonical Area/Absent\n");
            var reader = As<ITimeZoneCatalogReader>(new TimeZoneCatalogReader(new IanaVersionReader()));

            var catalog = reader.Read(directory);

            Assert.Equal(["Area/Canonical"], catalog.Definitions.Keys);
            Assert.Equal("Area/Canonical", catalog.Aliases["Area/Copied"]);
            Assert.Equal("Area/Canonical", catalog.Aliases["Area/Absent"]);

            File.WriteAllText(Path.Combine(directory, "tzdata.zi"), "L Area/Canonical\n");
            Assert.Throws<InvalidDataException>(() => reader.Read(directory));
            File.WriteAllText(Path.Combine(directory, "tzdata.zi"), "L Area/Missing Area/Dangling\n");
            Assert.Contains("targets missing zone",
                Assert.Throws<InvalidOperationException>(() => reader.Read(directory)).Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CatalogReaderRejectsEmptyMissingAndEscapingAliasCatalogs()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "version"), "2026c\n");
            var reader = As<ITimeZoneCatalogReader>(new TimeZoneCatalogReader(new IanaVersionReader()));
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory));

            var realZone = Path.Combine(directory, "RealZone");
            File.WriteAllBytes(realZone, BuildTzif("UTC0"));
            File.CreateSymbolicLink(Path.Combine(directory, "MissingAlias"), "Missing");
            var missing = Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
            Assert.Contains("targets missing zone", missing.Message);
            File.Delete(Path.Combine(directory, "MissingAlias"));
            File.Delete(realZone);

            var outside = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            File.WriteAllBytes(outside, BuildTzif("UTC0"));
            try
            {
                File.CreateSymbolicLink(Path.Combine(directory, "EscapingAlias"), outside);
                Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
            }
            finally
            {
                File.Delete(outside);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void VersionReaderRejectsMissingAndMalformedIdentity()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var reader = As<IIanaVersionReader>(new IanaVersionReader());
            Assert.Throws<ArgumentException>(() => reader.Read(""));
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
            File.WriteAllText(Path.Combine(directory, "tzdata.zi"), "invalid\n");
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
            File.WriteAllText(Path.Combine(directory, "tzdata.zi"), string.Empty);
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
            File.WriteAllText(Path.Combine(directory, "version"), "bad");
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
            File.WriteAllText(Path.Combine(directory, "version"), "2026C");
            Assert.Throws<InvalidOperationException>(() => reader.Read(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CompositionRootAndConstructorsValidateEveryDependency()
    {
        Assert.IsAssignableFrom<ITimeZoneToolApplication>(Program.Create());
        Assert.Equal(1, Program.Main(["invalid"]));
        Assert.Throws<ArgumentNullException>(() =>
            new TimeZoneCatalogReader(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new TimeZoneToolApplication(null!, new FixedGenerationCommand(
                Manifest())));
        Assert.Throws<ArgumentNullException>(() =>
            new TimeZoneToolApplication(new FixedCommandLineParser(), null!));

        var catalog = new FixedCatalogReader(new TimeZoneCatalog(
            "2026c",
            ImmutableDictionary<string, TimeZoneDefinition>.Empty,
            ImmutableDictionary<string, string>.Empty));
        var selector = new TimeZoneSelectionSelector();
        var assets = new TimeZoneAssetEncoder();
        var brotli = new BrotliAssetCompressor();
        var manifests = new TimeZoneManifestEncoder();
        var loaders = new TimeZoneBrowserLoaderEncoder();
        var writer = new RecordingArtifactWriter();
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            null!, selector, assets, brotli, manifests, loaders, writer));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            catalog, null!, assets, brotli, manifests, loaders, writer));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            catalog, selector, null!, brotli, manifests, loaders, writer));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            catalog, selector, assets, null!, manifests, loaders, writer));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            catalog, selector, assets, brotli, null!, loaders, writer));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            catalog, selector, assets, brotli, manifests, null!, writer));
        Assert.Throws<ArgumentNullException>(() => new TimeZoneGenerationCommand(
            catalog, selector, assets, brotli, manifests, loaders, null!));
    }

    [Fact]
    public void BrowserLoaderSkipsUtcAndMountsOnlySuccessfulAssetResponses()
    {
        var encoder = As<ITimeZoneBrowserLoaderEncoder>(
            new TimeZoneBrowserLoaderEncoder());
        var source = Encoding.UTF8.GetString(encoder.Encode("zones.nwtz"));

        Assert.Contains("timeZone == null", source);
        Assert.Contains("response.ok", source);
        Assert.Contains("\"/netwasm-sidecars\"", source);
        Assert.Contains("[`${programFileName}.tz-info`]", source);
        Assert.Contains("programFileName.includes(\"/\")", source);
        Assert.Contains("zones.nwtz", source);
        Assert.Throws<ArgumentException>(() => encoder.Encode(""));
    }

    private static TimeZoneDeploymentManifest Manifest() => new(
        1,
        "2026c",
        "identity",
        "asset",
        1,
        "brotli",
        1,
        "loader",
        []);

    private static TimeZoneDefinition Zone(string name, int offset) =>
        new(name, [.. "TZif2"u8, .. BitConverter.GetBytes(offset)]);

    // Asset format 2: magic, the IANA version, then (name, length, bytes) entries; a SHA-256 ends it.
    private static (string Name, byte[] Contents)[] ReadEntries(byte[] asset)
    {
        using var reader = new BinaryReader(new MemoryStream(asset[..^32]), Encoding.ASCII);
        Assert.Equal([0x4e, 0x57, 0x54, 0x5a, 2, 0, 0, 0], reader.ReadBytes(8));
        reader.ReadBytes(reader.ReadUInt16());
        var entries = new (string, byte[])[reader.ReadInt32()];
        for (var index = 0; index < entries.Length; index++)
        {
            var name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadUInt16()));
            entries[index] = (name, reader.ReadBytes(reader.ReadInt32()));
        }
        Assert.Equal(reader.BaseStream.Length, reader.BaseStream.Position);
        return entries;
    }

    private static T As<T>(object value) where T : class =>
        Assert.IsAssignableFrom<T>(value);

    private static byte[] BuildTzif(string footer)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        WriteHeader(writer, '2');
        WriteInt32(writer, 0);
        writer.Write((byte)1);
        WriteType(writer, 0, false);
        WriteType(writer, 3_600, true);
        writer.Write((byte)0);
        WriteHeader(writer, '2');
        WriteInt64(writer, 0);
        writer.Write((byte)1);
        WriteType(writer, 0, false);
        WriteType(writer, 3_600, true);
        writer.Write((byte)0);
        writer.Write((byte)'\n');
        writer.Write(Encoding.ASCII.GetBytes(footer));
        writer.Write((byte)'\n');
        return stream.ToArray();

        static void WriteHeader(BinaryWriter writer, char version)
        {
            writer.Write(Encoding.ASCII.GetBytes("TZif"));
            writer.Write((byte)version);
            writer.Write(new byte[15]);
            WriteInt32(writer, 0);
            WriteInt32(writer, 0);
            WriteInt32(writer, 0);
            WriteInt32(writer, 1);
            WriteInt32(writer, 2);
            WriteInt32(writer, 1);
        }

        static void WriteType(BinaryWriter writer, int offset, bool daylight)
        {
            WriteInt32(writer, offset);
            writer.Write(daylight ? (byte)1 : (byte)0);
            writer.Write((byte)0);
        }

        static void WriteInt32(BinaryWriter writer, int value)
        {
            writer.Write((byte)(value >> 24));
            writer.Write((byte)(value >> 16));
            writer.Write((byte)(value >> 8));
            writer.Write((byte)value);
        }

        static void WriteInt64(BinaryWriter writer, long value)
        {
            WriteInt32(writer, (int)(value >> 32));
            WriteInt32(writer, (int)value);
        }
    }

    private static void WriteTzifHeader(
        BinaryWriter writer,
        char version,
        int transitionCount,
        int typeCount)
    {
        writer.Write(Encoding.ASCII.GetBytes("TZif"));
        writer.Write((byte)version);
        writer.Write(new byte[15]);
        WriteBigEndian(writer, 0);
        WriteBigEndian(writer, 0);
        WriteBigEndian(writer, 0);
        WriteBigEndian(writer, transitionCount);
        WriteBigEndian(writer, typeCount);
        WriteBigEndian(writer, 1);
    }

    private static void WriteBigEndian(byte[] contents, int offset, int value)
    {
        contents[offset] = (byte)(value >> 24);
        contents[offset + 1] = (byte)(value >> 16);
        contents[offset + 2] = (byte)(value >> 8);
        contents[offset + 3] = (byte)value;
    }

    private static void WriteBigEndian(BinaryWriter writer, int value)
    {
        writer.Write((byte)(value >> 24));
        writer.Write((byte)(value >> 16));
        writer.Write((byte)(value >> 8));
        writer.Write((byte)value);
    }

    private static void WriteBigEndian(BinaryWriter writer, long value)
    {
        WriteBigEndian(writer, (int)(value >> 32));
        WriteBigEndian(writer, (int)value);
    }

    private sealed class RecordingArtifactWriter : IArtifactWriter
    {
        internal Dictionary<string, byte[]> Artifacts { get; } = [];

        public void Write(string path, byte[] contents) => Artifacts.Add(path, contents);
    }

    private sealed class FixedCatalogReader(TimeZoneCatalog catalog) : ITimeZoneCatalogReader
    {
        public TimeZoneCatalog Read(string sourceDirectory) => catalog;
    }

    private sealed class FixedCommandLineParser : ITimeZoneCommandLineParser
    {
        public TimeZoneGenerationRequest Parse(string[] arguments) => new(
            "source", "asset", "brotli", "manifest", "loader", ["Area/A"], false);
    }

    private sealed class FailingCommandLineParser : ITimeZoneCommandLineParser
    {
        public TimeZoneGenerationRequest Parse(string[] arguments) =>
            throw new ArgumentException("invalid options");
    }

    private sealed class FixedGenerationCommand(TimeZoneDeploymentManifest manifest) :
        ITimeZoneGenerationCommand
    {
        public TimeZoneDeploymentManifest Execute(TimeZoneGenerationRequest request) =>
            manifest;
    }
}
