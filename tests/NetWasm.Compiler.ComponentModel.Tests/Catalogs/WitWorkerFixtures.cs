// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// The documents, exports and types the worker type tests share.
internal static class WitWorkerFixtures
{
    // The real projector over the real actors, the references and the interface formatter replaceable.
    public static WitWorkerTypeProjector Projector(
        IWitWorkerTypeReferenceReader? references = null,
        IWitInterfaceSpecifierFormatter? interfaces = null) => new(
            new WitWorkerRootReader(),
            new WitWorkerTypeClosureWalker(
                references ?? References(),
                new WitTypeIdentityFormatter(new WitInterfaceSpecifierFormatter())),
            new WitWorkerHandleValidator(),
            new WitWorkerTypeDefiner(interfaces ?? new WitInterfaceSpecifierFormatter()));

    public static WitWorkerTypeReferenceReader References() =>
        new(WitWorkerReferenceComposition.CreateReaders());

    public static WitDocument Document(ImmutableArray<WitTypeDefinition> types) => new([], [
        new(0, "first", "example:types@1.0.0", [], []),
        new(1, "second", "other:types@2.0.0", [], []),
    ], [], types, "{}");

    public static WitWorkerExport Export(WitWorkerTypeReference? result) => new(
        "example:types/first@1.0.0/read", "interface", "first", "example:types/first@1.0.0",
        "first", "read", "read", [], result, new("freestanding"));

    public static WitTypeDefinition Type(int id, string? name, string json, int? owner = null)
    {
        using var parsed = JsonDocument.Parse(json);
        return new(id, name, parsed.RootElement.Clone(), owner);
    }

    public static void Invalid(Action action, string message) =>
        Assert.Contains(message, Assert.Throws<CompilerException>(action).Diagnostic.Message, StringComparison.Ordinal);
}
