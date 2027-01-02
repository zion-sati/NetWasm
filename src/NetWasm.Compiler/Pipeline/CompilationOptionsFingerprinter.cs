// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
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
        // These say where a name leads and what it was, and nothing in the program's own assemblies changes with them.
        foreach (var facade in options.MetadataReferencePaths.IsDefault ? [] : options.MetadataReferencePaths)
            Add("metadata-reference", $"{facade}={Stamp(facade)}");
        foreach (var contract in options.OriginalContractReferencePaths.IsDefault ? [] : options.OriginalContractReferencePaths)
            Add("original-contract", $"{contract}={Stamp(contract)}");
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
        foreach (var file in WitFiles(options.WitPath))
            Add("wit-content", $"{file}={Convert.ToHexString(XxHash128.Hash(File.ReadAllBytes(file)))}");
        Add("world", options.WitWorld);
        foreach (var (alias, target) in (options.ReferenceAssemblyAliases ?? ImmutableDictionary<string, string>.Empty)
                     .OrderBy(pair => pair.Key, StringComparer.Ordinal))
            Add("alias", $"{alias}:{target}");
        Add("type-names", options.EmitTypeNames);
        // What the collector asks of compiled code, not its name: collectors that ask the same share units.
        Add("reference-write-barrier", options.Collector?.HasGenerations ?? false);
        Add("stack-trace", options.EmitStackTrace);
        // A module served from the last compile reports nothing, and these ask for an error.
        Add("missing-api-as-error", options.MissingApiAsError);
        Add("javascript-interop-as-error", options.JavaScriptInteropAsError);
        Add("receiver-flow-audit", options.ReceiverFlowAudit);
        Add("value-set-audit", options.ValueSetAudit);
        Add("plain-core-module", options.PlainCoreModule);
        Add("javascript-boundary", options.UseJavaScriptExportBoundary);
        Add("host-files-at-once", options.HostFilesAnswerAtOnce);
        Add("host-takes-output", options.HostTakesOutput);
        Add("host-gives-symbols", options.HostGivesSymbols);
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
            Add("native-archive", $"{library}={path}={Stamp(path)}");
        foreach (var replacement in options.CallReplacements.IsDefault ? [] : options.CallReplacements)
            Add("call-replacement", replacement);
        return Convert.ToHexString(XxHash128.Hash(Encoding.UTF8.GetBytes(text.ToString())));
    }

    // A folder's packages may lie in folders of it.
    private static IEnumerable<string> WitFiles(string? path) => Directory.Exists(path)
        ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
        : File.Exists(path) ? [path] : [];

    private static string Stamp(string path)
    {
        var file = new System.IO.FileInfo(path);
        return file.Exists ? $"{file.Length}:{file.LastWriteTimeUtc.Ticks}" : "missing";
    }
}
