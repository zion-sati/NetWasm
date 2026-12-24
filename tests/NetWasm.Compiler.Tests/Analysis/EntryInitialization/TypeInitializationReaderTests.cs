// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class TypeInitializationReaderTests
{
    [Theory]
    [InlineData(true, true, "OnAccess")]
    [InlineData(true, false, "Precise")]
    [InlineData(false, true, "None")]
    [InlineData(false, false, "None")]
    public void ATypesInitializerAndItsFlagDecideWhenItRuns(bool initializer, bool beforeFieldInit, string expected)
    {
        var program = new Repositories(initializer, beforeFieldInit);

        Assert.Equal(expected, new TypeInitializationReader(program, program).Read(A.Type).ToString());
    }

    private sealed class Repositories(bool initializer, bool beforeFieldInit) : ITypeRepository, IMethodRepository
    {
        private static readonly EntityKey Constructor = new(Assembly, 0x06000002);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", "A", false, [], initializer ? [Constructor] : []) { IsBeforeFieldInit = beforeFieldInit };

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, A.Type, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    }
}
