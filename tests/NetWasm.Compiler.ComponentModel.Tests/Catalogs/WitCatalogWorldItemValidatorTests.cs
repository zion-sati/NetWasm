// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

using static WitCatalogShapes;

public sealed class WitCatalogWorldItemValidatorTests
{
    private readonly IWitCatalogWorldItemValidator _validator =
        Assert.IsAssignableFrom<IWitCatalogWorldItemValidator>(new WitCatalogWorldItemValidator());

    [Fact]
    public void AcceptsInterfacesTheDocumentDefinesAndFunctions()
    {
        var document = new WitDocument([], [Interface(0, "api", Function("run", [], null))], [], [], "{}");
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11",
            [new("api", 0, null)], [new("run", null, Function("run", [], null))]);

        _validator.Validate(document, world);
    }

    [Fact]
    public void RejectsAnInvalidImportOrExport()
    {
        var document = new WitDocument([], [Interface(0, "api", Function("run", [], null))], [], [], "{}");
        var invalidItems = new WitWorldItem[]
        {
            null!,
            new("missing", null, null),
            new("mixed", 0, Function("run", [], null)),
            new("unknown", 2, null),
        };

        foreach (var item in invalidItems)
        {
            AssertContractFailure(() => _validator.Validate(
                document, new(0, "command", "wasi:cli@0.2.11", [item], [])));
            AssertContractFailure(() => _validator.Validate(
                document, new(0, "command", "wasi:cli@0.2.11", [], [item])));
        }
    }

    [Fact]
    public void RejectsAnItemWhoseInterfaceTheDocumentLeftUndefined()
    {
        AssertContractFailure(() => _validator.Validate(
            new([], [null!], [], [], "{}"),
            new(0, "command", "wasi:cli@0.2.11", [], [new("missing", 0, null)])));
    }
}
