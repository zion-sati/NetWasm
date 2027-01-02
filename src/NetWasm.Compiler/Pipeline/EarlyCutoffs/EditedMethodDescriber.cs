// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedMethodDescriber(ISourceMethodNamer names) : IEditedMethodDescriber
{
    private const int Named = 2;

    private readonly ISourceMethodNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string Describe(IReadOnlyCollection<EntityKey> edited, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(metadata);
        var methods = edited.Select(metadata.Methods.GetMethod)
            .Select(method => _names.Name(metadata.Symbols.Format(method.DeclaringType), method.Name)).Distinct(StringComparer.Ordinal).ToArray();
        return methods.Length switch
        {
            // Only new members, or only the lines of the sources.
            0 => "this edit",
            <= Named => $"the edit of {string.Join(" and ", methods)}",
            _ => string.Create(CultureInfo.InvariantCulture, $"the edit of {methods[0]} and {methods.Length - 1} other methods"),
        };
    }
}
