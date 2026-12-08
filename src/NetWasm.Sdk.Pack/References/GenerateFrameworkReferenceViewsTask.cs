// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Mono.Cecil;
using System.Security.Cryptography;
using System.Text;
using MsBuildTask = Microsoft.Build.Utilities.Task;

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
            // The last invocation's answer for each reference, kept beside the views: a build
            // whose references and platform are the files they were reads no assembly again.
            var platformPath = Path.GetFullPath(PlatformPath);
            var stamps = ReferenceViewStamps.Read(OutputDirectory, Stamp(platformPath));
            var kept = new ReferenceViewStamps(Stamp(platformPath));
            byte[]? platformBytes = null;
            AssemblyDefinition? platform = null;
            var views = new List<ITaskItem>();
            try
            {
                foreach (var reference in References)
                {
                    var packageId = reference.GetMetadata("NuGetPackageId");
                    if (string.IsNullOrEmpty(packageId)) continue;
                    var inputPath = Path.GetFullPath(reference.ItemSpec);
                    var stamp = $"{packageId}|{Stamp(inputPath)}";
                    // Stable per input, independent of its changing contents.
                    var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(inputPath)));
                    var output = Path.GetFullPath(Path.Combine(OutputDirectory, key, Path.GetFileName(inputPath)));
                    if (output == inputPath)
                        throw new ArgumentException("A reference view must not overwrite its implementation.");
                    if (stamps?.Find(inputPath, stamp) is { } viewed && (!viewed || File.Exists(output)))
                    {
                        kept.Add(inputPath, stamp, viewed);
                        if (viewed) views.Add(View(reference, output, inputPath));
                        continue;
                    }
                    platformBytes ??= File.ReadAllBytes(platformPath);
                    platform ??= AssemblyDefinition.ReadAssembly(new MemoryStream(platformBytes));
                    var bytes = File.ReadAllBytes(inputPath);
                    using var implementation = AssemblyDefinition.ReadAssembly(new MemoryStream(bytes));
                    var names = selector.SelectTypes(new(packageId, implementation, platform));
                    kept.Add(inputPath, stamp, names.Count != 0);
                    if (names.Count == 0) continue;
                    var image = builder.Build(new(bytes, platformBytes, names));
                    // Byte equality preserves incremental timestamps.
                    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                    if (!File.Exists(output) || !File.ReadAllBytes(output).AsSpan().SequenceEqual(image))
                        File.WriteAllBytes(output, image);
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
        var item = new TaskItem(reference) { ItemSpec = output };
        item.SetMetadata("NetWasmOriginalReference", inputPath);
        item.SetMetadata("NetWasmMetadataReference", "true");
        return item;
    }

    // A file is the one it was while its length and last write are; a missing one fails the
    // read that needs it, as it did before.
    private static string Stamp(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? $"{file.Length}|{file.LastWriteTimeUtc.Ticks}" : "missing";
    }
}

/// <summary>
/// Whether each reference had a view, as of the files' stamps when it was answered. The header
/// names this task's own build and the platform's stamp, so a new SDK or platform answers anew.
/// </summary>
internal sealed class ReferenceViewStamps(string platform)
{
    private const string FileName = "views.stamps";
    private static readonly string Version =
        typeof(ReferenceViewStamps).Assembly.ManifestModule.ModuleVersionId.ToString("N");
    private readonly Dictionary<string, (string Stamp, bool Viewed)> entries = new(StringComparer.Ordinal);

    private string Header => $"{Version}|{platform}";

    public bool IsEmpty => entries.Count == 0;

    public void Add(string input, string stamp, bool viewed) => entries[input] = (stamp, viewed);

    public bool? Find(string input, string stamp) =>
        entries.TryGetValue(input, out var entry) && entry.Stamp == stamp ? entry.Viewed : null;

    public static ReferenceViewStamps? Read(string directory, string platform)
    {
        var path = Path.Combine(directory, FileName);
        if (!File.Exists(path)) return null;
        var stamps = new ReferenceViewStamps(platform);
        using var reader = new StreamReader(path, Encoding.UTF8);
        if (reader.ReadLine() != stamps.Header) return null;
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split('\t');
            if (fields.Length != 3 || fields[2] is not ("0" or "1")) return null;
            stamps.Add(fields[0], fields[1], fields[2] == "1");
        }
        return stamps;
    }

    public void Write(string directory)
    {
        var text = new StringBuilder().Append(Header).Append('\n');
        foreach (var (input, (stamp, viewed)) in entries.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            text.Append(input).Append('\t').Append(stamp).Append('\t').Append(viewed ? '1' : '0').Append('\n');
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, FileName);
        var content = text.ToString();
        if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != content)
            File.WriteAllText(path, content, new UTF8Encoding(false));
    }
}
