// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// Chooses among the files that the build named, as the compiler server of the SDK does: the one in the folder, then the one of
/// exactly the version that is asked for, then the newest.
/// </summary>
internal sealed class AnalyzerFileFinder(IEnumerable<string> files) : IAnalyzerFileFinder
{
    private const string Texts = ".resources";

    private readonly FrozenSet<string> _files = files.ToFrozenSet(StringComparer.Ordinal);

    public string? Find(AssemblyName name, string folder)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentException.ThrowIfNullOrEmpty(folder);
        var beside = Path.Combine(folder, name.Name + ".dll");
        if (_files.Contains(beside)) return beside;
        if (name.CultureInfo is { } culture && name.Name!.EndsWith(Texts, StringComparison.OrdinalIgnoreCase)) return FindTexts(name.Name[..^Texts.Length], culture, folder);
        // The name of a file is not always that of its assembly.
        return _files.Where(file => Path.GetFileNameWithoutExtension(file).Equals(name.Name, StringComparison.OrdinalIgnoreCase)).Order()
            .Select(static file => (File: file, Name: AssemblyName.GetAssemblyName(file))).Where(other => other.Name.Name == name.Name)
            .OrderByDescending(other => other.Name.Version == name.Version).ThenByDescending(static other => other.Name.Version).FirstOrDefault().File;
    }

    // Beside a library that the build named, and else those of a wider culture. The build does not name these files.
    private string? FindTexts(string library, CultureInfo culture, string folder)
    {
        if (!_files.Contains(Path.Combine(folder, library + ".dll"))) return null;
        for (; culture.Name.Length > 0; culture = culture.Parent)
        {
            var texts = Path.Combine(folder, culture.Name, library + Texts + ".dll");
            if (File.Exists(texts)) return texts;
        }
        return null;
    }
}
