// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace NetWasm.FastEdits.Hosting;

/// <summary>Gives this process the C# compiler and MSBuild of the build, which it does not bring.</summary>
internal sealed class BuildAssemblyResolver(string compilerFolder, string buildFolder)
{
    // Only these, or a generator would find what no compiler has.
    private static readonly ImmutableArray<string> FromCompiler = ["Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp"];
    // The third is what the first needs once an item has text that MSBuild escapes.
    private static readonly ImmutableArray<string> FromBuild = ["Microsoft.Build.Framework", "Microsoft.Build.Utilities.Core", "Microsoft.NET.StringTools"];

    public string? Find(AssemblyName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var library = name.Name ?? "";
        if (!FromCompiler.Contains(library) && !FromBuild.Contains(library) && !IsText(library)) return null;
        var file = Path.Combine(FromBuild.Contains(library) ? buildFolder : compilerFolder, name.CultureName ?? "", library + ".dll");
        return File.Exists(file) ? file : null;
    }

    public Assembly? Load(AssemblyLoadContext context, AssemblyName name)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Find(name) is { } file ? context.LoadFromAssemblyPath(file) : null;
    }

    // The errors of the C# compiler in the user's language.
    private static bool IsText(string name) => FromCompiler.Any(library => name == library + ".resources");
}
