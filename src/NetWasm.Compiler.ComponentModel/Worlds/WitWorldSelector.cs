// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Worlds;

public sealed class WitWorldSelector(IWitWorldSpecifierFormatter specifiers) : IWitWorldSelector
{
    // Writes wasm-tools' form, with WIT keywords escaped.
    private readonly IWitWorldSpecifierFormatter _specifiers = specifiers ??
        throw new ArgumentNullException(nameof(specifiers));

    public WitWorld SelectWorld(WitDocument document, string? requestedWorld)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (requestedWorld is null)
        {
            return document.Worlds.Length == 1
                ? document.Worlds[0]
                : throw ComponentException.Invalid(
                    "WIT input must contain exactly one world when no world is selected");
        }

        var matches = document.Worlds.Where(world =>
                string.Equals(world.Name, requestedWorld, StringComparison.Ordinal) ||
                string.Equals($"{world.Package}/{world.Name}", requestedWorld, StringComparison.Ordinal) ||
                string.Equals(WitInterface.FormatKey(world.Package, world.Name), requestedWorld, StringComparison.Ordinal) ||
                string.Equals(_specifiers.Format(world), requestedWorld, StringComparison.Ordinal))
            .ToArray();
        return matches.Length == 1
            ? matches[0]
            : throw ComponentException.Invalid(
                $"WIT world '{requestedWorld}' was not found or is ambiguous");
    }
}
