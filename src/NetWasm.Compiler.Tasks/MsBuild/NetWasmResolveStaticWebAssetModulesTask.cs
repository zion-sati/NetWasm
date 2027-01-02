// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

// After compilation, binds the module each reachable JSHost.ImportAsync call names. A library built for .NET's browser
// ships its JavaScript as a static web asset, served at _content/<PackageId>/<path>, and imports it by name and URL; a
// NetWasm host binds a program's modules before it starts, so the build finds the file by the call's URL and bundles
// it under the call's name. A name the project already supplies (a NetWasmJavaScriptModule item, HostSupplied or a
// NetWasmImportModule) needs no URL: the host completes the import with that module whatever the URL, as .NET's browser
// runtime returns the module it first imported under a name. A name or URL the build cannot know fails here, naming the
// call, instead of the import failing when the program runs.
public sealed partial class NetWasmResolveStaticWebAssetModulesTask : Microsoft.Build.Utilities.Task
{
    private const string ContentPrefix = "_content/";
    private readonly IHostInteropManifestReader _manifests;

    public NetWasmResolveStaticWebAssetModulesTask()
        : this(CompilerTaskComposition.CreateHostInteropManifestReader())
    {
    }

    internal NetWasmResolveStaticWebAssetModulesTask(IHostInteropManifestReader manifests)
    {
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
    }

    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    [Required]
    public string Target { get; set; } = string.Empty;

    // The project's NetWasmJavaScriptModule items, after its references' and packages' have joined them.
    public ITaskItem[] Modules { get; set; } = [];

    // NetWasmImportModule items: modules declared as supplied at run time.
    public ITaskItem[] DeclaredImportModules { get; set; } = [];

    // The StaticWebAsset items packages declare: each file with its BasePath (_content/<PackageId>) and RelativePath.
    public ITaskItem[] StaticWebAssets { get; set; } = [];

    // Each referenced project's web root, with its BasePath (_content/<PackageId>) and Owner.
    public ITaskItem[] ProjectWebRoots { get; set; } = [];

    // The app's own web root (wwwroot), for a URL outside _content.
    public string AppWebRoot { get; set; } = string.Empty;

    public string ProjectOwner { get; set; } = string.Empty;

    // The modules bound here: each file, with its Module name and NetWasmJavaScriptModuleOwner.
    [Output]
    public ITaskItem[] ResolvedModules { get; private set; } = [];

    public override bool Execute()
    {
        HostInteropManifest manifest;
        try
        {
            manifest = _manifests.Read(ManifestPath, Target);
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK060: {TaskFailureText.Describe(exception)}");
            return false;
        }
        if (manifest.ModuleImports.IsDefaultOrEmpty) return true;
        var supplied = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in Modules)
        {
            var name = module.GetMetadata("Module");
            supplied.Add(name.Length != 0 ? name : module.ItemSpec);
        }
        foreach (var module in DeclaredImportModules) supplied.Add(module.ItemSpec);
        var bound = new Dictionary<string, (string File, string Url, string Caller, string Owner)>(StringComparer.Ordinal);
        foreach (var import in manifest.ModuleImports)
        {
            if (import.Module is null)
            {
                Log.LogError(
                    $"NWSDK111: JSHost.ImportAsync in {import.Caller} imports a module whose name is not a constant. NetWasm " +
                    "binds a program's JavaScript modules before it starts, so it must know each name the program imports: " +
                    "pass the module name as a string literal (a const, or a parameter every caller passes one for).");
                continue;
            }
            if (supplied.Contains(import.Module)) continue;
            if (Resolve(import) is not { } file) continue;
            if (bound.TryGetValue(import.Module, out var earlier))
            {
                if (!string.Equals(earlier.File, file.Path, StringComparison.Ordinal))
                {
                    Log.LogError(
                        $"NWSDK109: JSHost.ImportAsync binds module '{import.Module}' to two files: '{earlier.Url}' in " +
                        $"{earlier.Caller} ({earlier.File}) and '{import.Url}' in {import.Caller} ({file.Path}). A browser keeps " +
                        "whichever import ran first, so give each module its own name.");
                }
                continue;
            }
            bound[import.Module] = (file.Path, import.Url!, import.Caller, file.Owner);
        }
        ResolvedModules =
        [
            .. bound.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry =>
            {
                var item = LiteralItem.Of(entry.Value.File);
                item.SetText("Module", entry.Key);
                item.SetText("NetWasmJavaScriptModuleOwner", entry.Value.Owner);
                return (ITaskItem)item;
            }),
        ];
        return !Log.HasLoggedErrors;
    }

    // The file the call's URL names, or null after logging why there is none.
    private (string Path, string Owner)? Resolve(HostInteropModuleImport import)
    {
        var supply = $"Bundle it with <NetWasmJavaScriptModule Include=\"<file>\" Module=\"{import.Module}\" />, or, if the " +
            $"host passes it to open(), declare it: <NetWasmJavaScriptModule Include=\"{import.Module}\" HostSupplied=\"true\" />.";
        if (import.Url is null)
        {
            Log.LogError(
                $"NWSDK112: JSHost.ImportAsync in {import.Caller} imports module '{import.Module}', which nothing supplies, " +
                $"from a URL that is not a constant, so the build cannot find its file. {supply}");
            return null;
        }
        if (WebPath(import.Url) is not { } path)
        {
            Log.LogError(
                $"NWSDK112: JSHost.ImportAsync in {import.Caller} imports module '{import.Module}', which nothing supplies, " +
                $"from '{import.Url}', which is not a path in the app or a package's static web assets. {supply}");
            return null;
        }
        if (path.StartsWith(ContentPrefix, StringComparison.Ordinal) && path.IndexOf('/', ContentPrefix.Length) is var end && end > 0)
        {
            var basePath = path[..end];
            var relativePath = path[(end + 1)..];
            foreach (var asset in StaticWebAssets)
            {
                if (string.Equals(asset.GetMetadata("BasePath").Trim('/'), basePath, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(AssetPath(asset.GetMetadata("RelativePath")), relativePath, StringComparison.Ordinal) &&
                    File.Exists(asset.ItemSpec))
                {
                    var owner = asset.GetMetadata("SourceId");
                    return (Path.GetFullPath(asset.ItemSpec), owner.Length != 0 ? owner : basePath[ContentPrefix.Length..]);
                }
            }
            foreach (var root in ProjectWebRoots)
            {
                var candidate = Path.Combine(root.ItemSpec, relativePath);
                if (string.Equals(root.GetMetadata("BasePath").Trim('/'), basePath, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(candidate))
                {
                    return (Path.GetFullPath(candidate), root.GetMetadata("Owner"));
                }
            }
            Log.LogError(
                $"NWSDK112: JSHost.ImportAsync in {import.Caller} imports module '{import.Module}' from '{import.Url}', but no " +
                $"package or referenced project serves '{relativePath}' under '{basePath}' among its static web assets. " +
                $"Reference the package or project that ships it. {supply}");
            return null;
        }
        if (AppWebRoot.Length != 0 && Path.Combine(AppWebRoot, path) is var own && File.Exists(own))
        {
            return (Path.GetFullPath(own), ProjectOwner);
        }
        Log.LogError(
            $"NWSDK112: JSHost.ImportAsync in {import.Caller} imports module '{import.Module}' from '{import.Url}', but the " +
            $"app has no file '{path}' in its web root{(AppWebRoot.Length == 0 ? string.Empty : $" ({AppWebRoot})")}. {supply}");
        return null;
    }

    // A URL's path from the site's root: its query and fragment dropped, and ./ ../ and / resolved. A URL with a scheme
    // or a host is not a file the build can bundle.
    internal static string? WebPath(string url)
    {
        var end = url.IndexOfAny(['?', '#']);
        var path = (end < 0 ? url : url[..end]).Replace('\\', '/');
        if (path.Length == 0 || path.StartsWith("//", StringComparison.Ordinal) || SchemePattern().IsMatch(path)) return null;
        var segments = new List<string>();
        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0 || segment == ".") continue;
            if (segment == "..")
            {
                if (segments.Count != 0) segments.RemoveAt(segments.Count - 1);
                continue;
            }
            segments.Add(Uri.UnescapeDataString(segment));
        }
        return segments.Count == 0 ? null : string.Join('/', segments);
    }

    // A static web asset's RelativePath without the fingerprint pattern .NET's SDK writes into it (#[.{fingerprint}]?),
    // as the URL a library imports names the file without a fingerprint.
    internal static string AssetPath(string relativePath) =>
        FingerprintPattern().Replace(relativePath.Replace('\\', '/'), string.Empty).TrimStart('/');

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]*:")]
    private static partial Regex SchemePattern();

    [GeneratedRegex(@"#\[[^\]]*\][?!]?")]
    private static partial Regex FingerprintPattern();
}
