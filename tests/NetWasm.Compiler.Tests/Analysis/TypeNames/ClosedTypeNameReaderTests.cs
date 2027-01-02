// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static ClosedTypeShapes;

public sealed class ClosedTypeNameReaderTests
{
    [Theory]
    [InlineData(nameof(TypeNameKind.Name), "name")]
    [InlineData(nameof(TypeNameKind.FullName), "full Fixtures.Value from CoreLib!")]
    [InlineData(nameof(TypeNameKind.DisplayName), "display")]
    public void ReadsEachNameFromTheFormatterOfTheNamesFile(string kind, string expected) =>
        Assert.Equal(expected, Reader().Read(Enum.Parse<TypeNameKind>(kind), Type(isValueType: true)));

    [Fact]
    public void RejectsMissingInputs()
    {
        var names = new Names();
        var definitions = new ClosedTypeDefinitions();
        var assemblies = new Assemblies();
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeNameReader(null!, definitions, assemblies, assemblies));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeNameReader(names, null!, assemblies, assemblies));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeNameReader(names, definitions, null!, assemblies));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeNameReader(names, definitions, assemblies, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(TypeNameKind.Name, null!));
    }

    private static ClosedTypeNameReader Reader()
    {
        var assemblies = new Assemblies();
        return new(new Names(), new ClosedTypeDefinitions(), assemblies, assemblies);
    }

    private sealed class Names : IRuntimeTypeNameFormatter
    {
        public RuntimeTypeSymbol Format(
            int typeId,
            CliTypeIdentity identity,
            ITypeDefinitionResolver definitions,
            IReadOnlyDictionary<CliTypeIdentity, string> genericParameterNames,
            Func<CliTypeIdentity, string> assemblyName)
        {
            Assert.IsType<ClosedTypeDefinitions>(definitions);
            Assert.Empty(genericParameterNames);
            return new(typeId, "name", "namespace", $"full {identity.FullName} from {assemblyName(identity)}", "display");
        }
    }

    private sealed class Assemblies : IRuntimeTypeAssemblyResolver, IAssemblyIdentityFormatter
    {
        public AssemblyIdentity Resolve(CliTypeIdentity type) => Assembly;

        public string Format(AssemblyIdentity identity) => identity.Name + "!";
    }
}
