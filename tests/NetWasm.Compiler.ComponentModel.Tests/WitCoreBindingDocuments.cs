// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Tests;

// WIT documents of one interface and one world, for the core binding tests.
internal static class WitCoreBindingDocuments
{
    public static (WitDocument Document, WitWorld World) FunctionDocument(
        string worldItemName,
        params WitWorldItem[] additionalExports)
    {
        var function = new WitFunction(
            "add-value",
            [],
            new WitTypeReference.Primitive("s32"),
            new WitFunctionKind("freestanding"));
        var definition = new WitInterface(
            0,
            "math-api",
            "example:worker@1.0.0",
            ImmutableDictionary<string, int>.Empty,
            [function]);
        var world = new WitWorld(
            0,
            "application",
            "example:worker@1.0.0",
            [],
            [new WitWorldItem(worldItemName, 0, null), .. additionalExports]);
        return (Document(definition, world, []), world);
    }

    public static WitDocument Document(
        WitInterface definition,
        WitWorld world,
        ImmutableArray<WitTypeDefinition> types) => new(
        [new WitPackage(
            0,
            "example:worker@1.0.0",
            ImmutableDictionary<string, int>.Empty.Add(definition.Name, 0),
            ImmutableDictionary<string, int>.Empty.Add(world.Name, 0))],
        [definition],
        [world],
        types,
        "{}");
}
