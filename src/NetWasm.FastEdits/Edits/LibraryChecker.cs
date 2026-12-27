// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Edits;

internal sealed class LibraryChecker : ILibraryChecker
{
    public void Check(EmittedAssembly built, EmittedAssembly edited)
    {
        ArgumentNullException.ThrowIfNull(built);
        ArgumentNullException.ThrowIfNull(edited);
        if (Libraries(edited).Except(Libraries(built)).FirstOrDefault() is { } added)
            throw new BuildNeededException($"The last build did not use {added}.");
    }

    private static List<string> Libraries(EmittedAssembly assembly)
    {
        using var file = new PEReader(assembly.Assembly);
        var reader = file.GetMetadataReader();
        return [.. reader.AssemblyReferences.Select(handle => reader.GetString(reader.GetAssemblyReference(handle).Name))];
    }
}
