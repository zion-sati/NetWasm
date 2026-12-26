// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.IO.Hashing;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// The list of source files is no option here: only the diagnostic artifacts read it, and a compile that writes them keeps
// no units. What a stack trace calls a file comes from the program's symbols.
internal sealed class CompilationOptionsFingerprinter : ICompilationOptionsFingerprinter
{
    public string Fingerprint(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var text = new StringBuilder();
        void Add(string name, object? value) =>
            text.Append(name).Append('=').Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\u001F');
        Add("input", options.EntryAssemblyPath);
        // A hot-reload build's edit may be the first to use a library; the comparison of the assemblies sees one that is
        // gone or replaced (RunningProgramReader).
        foreach (var reference in options.HotReloadAssemblies.IsEmpty ? options.ReferencePaths : []) Add("reference", reference);
        Add("entry-type", options.EntryTypeName);
        Add("entry-method", options.EntryMethodName);
        // A hot-reload build's edit may move the entry point's row; the last compile's must still be the entry
        // (KeptCompilationReader).
        Add("entry-token", options.HotReloadAssemblies.IsEmpty ? options.EntryMethodToken : null);
        Add("entry-kind", options.EntryPointKind);
        foreach (var export in options.Exports) Add("export", $"{export.Name}:{export.TypeName}:{export.MethodName}");
        Add("target", options.Target);
        Add("diagnostic-trace", options.DiagnosticTracePath);
        Add("wit", options.WitPath);
        Add("wit-content", options.WitPath is { } wit && File.Exists(wit)
            ? Convert.ToHexString(XxHash128.Hash(File.ReadAllBytes(wit)))
            : null);
        Add("world", options.WitWorld);
        foreach (var (alias, target) in (options.ReferenceAssemblyAliases ?? ImmutableDictionary<string, string>.Empty)
                     .OrderBy(pair => pair.Key, StringComparer.Ordinal))
            Add("alias", $"{alias}:{target}");
        Add("type-names", options.EmitTypeNames);
        // What the collector asks of compiled code, not its name: collectors that ask the same share units.
        Add("reference-write-barrier", options.Collector?.HasGenerations ?? false);
        Add("stack-trace", options.EmitStackTrace);
        Add("javascript-boundary", options.UseJavaScriptExportBoundary);
        Add("host-files-at-once", options.HostFilesAnswerAtOnce);
        Add("project", options.ProjectDirectory);
        Add("path-map", options.PathMap);
        Add("structured-diagnostics", options.StructuredDiagnostics);
        Add("optimization", options.Optimization);
        Add("overrides", options.OptimizationOverrides);
        foreach (var module in options.ImportModules) Add("import-module", module);
        foreach (var assembly in options.HotReloadAssemblies) Add("hot-reload-assembly", assembly);
        // A verified build's edits add nothing to the module (HotReloadPreparationBuilder), so it takes over no module that
        // edits have added to.
        if (!options.HotReloadAssemblies.IsEmpty) Add("hot-reload-verified", options.VerifyCompiledUnits);
        Add("binds-linked-native", options.LinkedNativeLibraries is not null);
        foreach (var (name, value) in options.FeatureSwitches.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            Add("feature-switch", $"{name}={value}");
        foreach (var (name, value) in options.RuntimeProperties)
            Add("runtime-property", $"{name}={value}");
        foreach (var library in (options.LinkedNativeLibraries ?? []).Order(StringComparer.Ordinal))
            Add("native-library", library);
        // An archive gives a C variadic function the type its stubs call; one that changes changes them.
        foreach (var (library, path) in options.NativeArchives.IsDefault ? [] : options.NativeArchives)
            Add("native-archive", $"{library}={path}={ArchiveStamp(path)}");
        foreach (var replacement in options.CallReplacements.IsDefault ? [] : options.CallReplacements)
            Add("call-replacement", replacement);
        return Convert.ToHexString(XxHash128.Hash(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static string ArchiveStamp(string path)
    {
        var file = new System.IO.FileInfo(path);
        return file.Exists ? $"{file.Length}:{file.LastWriteTimeUtc.Ticks}" : "missing";
    }
}
