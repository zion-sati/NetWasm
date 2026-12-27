// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmFunctionTypeReaderTests
{
    [Fact]
    public void ImportsComeFirst()
    {
        byte[] table = [.. Name("m"), .. Name("t"), 1, .. FuncrefTable(1)];
        var module = Module(
            Section(1, Vec(Types)), Section(2, Vec(ImportFunction("m", "a", 2), table, ImportFunction("m", "b", 1))),
            Section(3, Vec(U(0))), Section(4, Vec(FuncrefTable(1))), Section(10, Vec(Body([], Get(0)))));

        var types = new WasmFunctionTypeReader().Read(module);

        Assert.Equal([2u, 1u, 0u], types.OfFunctions);
        Assert.Equal(2, types.ImportedFunctionCount);
        Assert.Equal([1, 0, 1], types.ParameterCounts);
        Assert.Equal(2u, types.TableCount);
    }

    [Fact]
    public void RejectsAMissingModule() => Assert.Throws<ArgumentNullException>(() => new WasmFunctionTypeReader().Read(null!));
}
