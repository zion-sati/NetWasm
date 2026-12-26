// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Reach;

public sealed class EntryCalledMethodClassifierTests
{
    [Theory]
    [InlineData("LoadTypeSymbols", "", "ProgramSidecars", true)]
    [InlineData("Load", "", "ProgramSidecars", false)]
    [InlineData(".cctor", "", "<Module>", true)]
    [InlineData(".cctor", "Names", "<Module>", false)]
    [InlineData(".cctor", "", "Program", false)]
    [InlineData("Main", "", "<Module>", false)]
    public void TheEntryCallsPreflightsAndModuleInitializers(string method, string space, string type, bool called)
    {
        var program = new Program(space, type);
        Assert.Equal(called, new EntryCalledMethodClassifier(program, program).Classify(ValueFlowFixtures.Main.Definition with { Name = method }));
    }

    [Fact]
    public void TheMethodIsRequired()
    {
        var program = new Program("", "");
        Assert.Throws<ArgumentNullException>(() => new EntryCalledMethodClassifier(program, program).Classify(null!));
    }

    private sealed class Program(string space, string name) : IStartupPreflightClassifier, ITypeRepository
    {
        public StartupPreflight? Classify(MethodDefinitionModel method) =>
            method.Name == "LoadTypeSymbols" ? StartupPreflight.TypeSymbols : null;

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, space, name, false, [], []);
    }
}
