// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Mono.Cecil;
using System.Security.Cryptography;
using System.Text;
using MsBuildTask = Microsoft.Build.Utilities.Task;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Sdk.Pack.References;

/// <summary>Materializes compile-only views while retaining each original input identity.</summary>
public sealed class GenerateFrameworkReferenceViewsTask : MsBuildTask
{
    private readonly IFrameworkReferenceTypeSelector selector;
    private readonly IFrameworkReferenceViewBuilder builder;

    public GenerateFrameworkReferenceViewsTask() : this(
        new CompatibleFrameworkReferenceTypeSelector(new FrameworkReferenceTypeSelector(),
            new FrameworkTypeContractChecker(new FrameworkContractTypeComparer(),
                new FrameworkTypeHierarchyReader(new FrameworkReferenceTypeRewriter(), new FrameworkContractTypeComparer()))),
        new FrameworkReferenceViewBuilder(new FrameworkReferenceTypeRewriter(),
            new FrameworkTypeContractChecker(new FrameworkContractTypeComparer(),
                new FrameworkTypeHierarchyReader(new FrameworkReferenceTypeRewriter(), new FrameworkContractTypeComparer()))))
    { }

    public GenerateFrameworkReferenceViewsTask(IFrameworkReferenceTypeSelector selector, IFrameworkReferenceViewBuilder builder)
    {
        this.selector = selector ?? throw new ArgumentNullException(nameof(selector));
        this.builder = builder ?? throw new ArgumentNullException(nameof(builder));
    }

    [Required] public ITaskItem[] References { get; set; } = [];
    [Required] public string PlatformPath { get; set; } = "";
    [Required] public string OutputDirectory { get; set; } = "";
    [Output] public ITaskItem[] Views { get; private set; } = [];

    public override bool Execute()
    {
        Views = [];
        try
        {
            // The last invocation's answer for each reference, kept beside the views. The stamps
            // hold each file's SHA-256, never its timestamp: a package replaced in place with its
            // times kept is answered anew. Reading and hashing a reference is a small part of
            // parsing it.
            var platformPath = Path.GetFullPath(PlatformPath);
            var platformBytes = File.ReadAllBytes(platformPath);
            var platformHash = Hash(platformBytes);
            var stamps = ReferenceViewStamps.Read(OutputDirectory, platformHash);
            var kept = new ReferenceViewStamps(platformHash);
            AssemblyDefinition? platform = null;
            var views = new List<ITaskItem>();
            try
            {
                foreach (var reference in References)
                {
                    var packageId = reference.GetMetadata("NuGetPackageId");
                    if (string.IsNullOrEmpty(packageId)) continue;
                    var inputPath = Path.GetFullPath(reference.ItemSpec);
                    var bytes = File.ReadAllBytes(inputPath);
                    var stamp = $"{packageId}|{Hash(bytes)}";
                    // Stable per input, independent of its changing contents.
                    var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(inputPath)));
                    var output = Path.GetFullPath(Path.Combine(OutputDirectory, key, Path.GetFileName(inputPath)));
                    if (output == inputPath)
                        throw new ArgumentException("A reference view must not overwrite its implementation.");
                    // A view is reused only while it holds the bytes it was written with.
                    if (stamps?.Find(inputPath, stamp) is { } answer &&
                        (answer.Length == 0 || File.Exists(output) && Hash(File.ReadAllBytes(output)) == answer))
                    {
                        kept.Add(inputPath, stamp, answer);
                        if (answer.Length != 0) views.Add(View(reference, output, inputPath));
                        continue;
                    }
                    platform ??= AssemblyDefinition.ReadAssembly(new MemoryStream(platformBytes));
                    using var implementation = AssemblyDefinition.ReadAssembly(new MemoryStream(bytes));
                    var names = selector.SelectTypes(new(packageId, implementation, platform));
                    if (names.Count == 0)
                    {
                        kept.Add(inputPath, stamp, "");
                        continue;
                    }
                    var image = builder.Build(new(bytes, platformBytes, names));
                    // Byte equality preserves incremental timestamps.
                    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                    if (!File.Exists(output) || !File.ReadAllBytes(output).AsSpan().SequenceEqual(image))
                        File.WriteAllBytes(output, image);
                    kept.Add(inputPath, stamp, Hash(image));
                    views.Add(View(reference, output, inputPath));
                }
            }
            finally
            {
                platform?.Dispose();
            }
            // Most references have no view; remembering that is most of what the stamps save.
            if (!kept.IsEmpty) kept.Write(OutputDirectory);
            Views = views.ToArray();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            ArgumentException or BadImageFormatException or InvalidOperationException)
        {
            Log.LogError(null, "NWRF008", null, null, 0, 0, 0, 0,
                "Could not generate framework reference views: {0}", error.Message);
            return false;
        }
    }

    private static TaskItem View(ITaskItem reference, string output, string inputPath)
    {
        var item = LiteralItem.Copy(reference, output);
        item.SetText("NetWasmOriginalReference", inputPath);
        item.SetText("NetWasmMetadataReference", "true");
        return item;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}

/// <summary>
/// Each reference's answer as of its contents' SHA-256: the hash of its view, or empty when it has
/// none. The header names this task's build, Mono.Cecil's and the platform's hash, so a new SDK
/// or platform answers every reference anew. The stamps are only a cache: one that cannot be read
/// or written is answered without, and a reference whose path holds a control character is
/// never kept, so no path can write a line of its own.
/// </summary>
internal sealed class ReferenceViewStamps(string platform)
{
    internal const string FileName = "views.stamps";
    private static readonly string Version =
        typeof(ReferenceViewStamps).Assembly.ManifestModule.ModuleVersionId.ToString("N") + "|" +
        typeof(AssemblyDefinition).Assembly.ManifestModule.ModuleVersionId.ToString("N");
    private readonly Dictionary<string, (string Stamp, string View)> entries = new(StringComparer.Ordinal);

    private string Header => $"{Version}|{platform}";

    public bool IsEmpty => entries.Count == 0;

    public void Add(string input, string stamp, string view)
    {
        if (!input.Any(char.IsControl)) entries[input] = (stamp, view);
    }

    // The view's hash, empty for no view; null when the reference is not answered at this stamp.
    public string? Find(string input, string stamp) =>
        entries.TryGetValue(input, out var entry) && entry.Stamp == stamp ? entry.View : null;

    public static ReferenceViewStamps? Read(string directory, string platform)
    {
        var path = Path.Combine(directory, FileName);
        try
        {
            if (!File.Exists(path)) return null;
            var stamps = new ReferenceViewStamps(platform);
            var lines = File.ReadAllText(path, Encoding.UTF8).Split('\n');
            if (lines[0] != stamps.Header || lines[^1].Length != 0) return null;
            foreach (var line in lines.AsSpan(1, lines.Length - 2))
            {
                var fields = line.Split('\t');
                if (fields.Length != 3 || fields[2].Length is not (0 or 64)) return null;
                stamps.Add(fields[0], fields[1], fields[2]);
            }
            return stamps;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Write(string directory)
    {
        var text = new StringBuilder().Append(Header).Append('\n');
        foreach (var (input, (stamp, view)) in entries.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            text.Append(input).Append('\t').Append(stamp).Append('\t').Append(view).Append('\n');
        var path = Path.Combine(directory, FileName);
        var content = text.ToString();
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == content) return;
            // A concurrent build reads the last whole file or this one, never part of either.
            Directory.CreateDirectory(directory);
            File.WriteAllText(temporary, content, new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temporary); } catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
        }
    }
}
