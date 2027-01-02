// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmFunctionLengthReaderTests
{
    [Fact]
    public void ImportsComeFirstAndHaveNone()
    {
        var module = Module(
            Section(1, Vec(Types)), Section(2, Vec(ImportFunction("m", "a", 2))), Section(3, Vec(U(0), U(0))),
            Section(10, Vec(Body([], Get(0)), Body([], Get(0), Get(0), [Add]))));

        Assert.Equal([null, 4, 7], new WasmFunctionLengthReader().Read(module));
    }

    [Fact]
    public void RejectsAMissingModule() => Assert.Throws<ArgumentNullException>(() => new WasmFunctionLengthReader().Read(null!));
}
