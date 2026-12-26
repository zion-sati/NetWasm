// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Reflection.Metadata;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed partial class GeneratedNameChooser : IGeneratedNameChooser
{
    private readonly IGeneratedNameOrdinalRewriter _ordinals;
    private readonly IDefinitionNameReader _names;

    public GeneratedNameChooser(IGeneratedNameOrdinalRewriter ordinals, IDefinitionNameReader names)
    {
        _ordinals = ordinals ?? throw new ArgumentNullException(nameof(ordinals));
        _names = names ?? throw new ArgumentNullException(nameof(names));
    }

    public string Choose(MetadataReader reader, EntityHandle definition, DefinitionTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var number = tokens.Of(definition).ToString(CultureInfo.InvariantCulture);
        return PlaceInAssembly().Replace(_ordinals.Rewrite(_names.Read(reader, definition).Name, _ => number), number);
    }

    // An anonymous type's number, and a cached method group's.
    [GeneratedRegex(@"(?<=^<>f__AnonymousType)\d+|(?<=^<)\d+(?=>__)", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceInAssembly();
}
