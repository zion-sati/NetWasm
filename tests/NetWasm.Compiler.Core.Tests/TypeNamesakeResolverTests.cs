// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

// A compiler lookup of a type name: the only definition, or the owning assembly's among namesakes for the names no
// compiler rule recognizes by their bare name; any other name with namesakes fails naming their assemblies, since a
// rule that matches the bare name would take the program's type for the owner's.
public sealed class TypeNamesakeResolverTests
{
    private const string Owner = "Library";
    private const string Helpers = "System.Runtime.CompilerServices.RuntimeHelpers";
    private readonly TypeNamesakeResolver _resolver = new();

    [Fact]
    public void ANameWithoutADefinitionHasNoAnswer() => Assert.Null(_resolver.Resolve([], Owner));

    [Fact]
    public void TheOnlyDefinitionIsTheAnswerWhoeverDeclaresIt()
    {
        var program = Type("Program", "System", "String");

        Assert.Same(program, _resolver.Resolve([program], Owner));
    }

    [Theory]
    [InlineData(Helpers)]
    [InlineData("System.EnumAlgorithms")]
    [InlineData("System.ComponentModel.DataAnnotations.ValidatedPropertyTable")]
    [InlineData("System.Runtime.CompilerServices.Unsafe")]
    [InlineData("System.Runtime.InteropServices.MemoryMarshal")]
    [InlineData("System.Runtime.CompilerServices.NonZeroAddress")]
    [InlineData("System.Runtime.CompilerServices.InBoundsIndex")]
    [InlineData("System.Runtime.Intrinsics.Vector128")]
    [InlineData("System.Runtime.Intrinsics.Vector128`1")]
    public void TheOwnersDefinitionIsTheAnswerAmongNamesakesOfANameNoRuleMatchesBare(string fullName)
    {
        var owned = Type(Owner, fullName);
        var program = Type("Program", fullName);
        var other = Type("Other", fullName);

        Assert.Same(owned, _resolver.Resolve([program, owned], Owner));
        Assert.Same(owned, _resolver.Resolve([owned, program, other], Owner));
    }

    [Fact]
    public void NamesakesWithoutTheOwnersFailNamingTheirAssemblies()
    {
        var failure = Assert.Throws<CompilerException>(() =>
            _resolver.Resolve([Type("Program", Helpers), Type("Other", Helpers)], Owner));

        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains($"type '{Helpers}' was not found uniquely: defined in Program, Other", failure.Message,
            StringComparison.Ordinal);
    }

    // Compiler rules recognize these by their bare names, so a program's own one would be taken for CoreLib's: the
    // lookup fails even though CoreLib's is among the namesakes.
    [Theory]
    [InlineData("System.String")]
    [InlineData("System.Nullable`1")]
    [InlineData("System.Array")]
    [InlineData("System.Delegate")]
    [InlineData("System.Object")]
    public void NamesakesOfANameARuleMatchesBareFailEvenWithTheOwnersAmongThem(string fullName)
    {
        var failure = Assert.Throws<CompilerException>(() =>
            _resolver.Resolve([Type("Program", fullName), Type(Owner, fullName)], Owner));

        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains($"type '{fullName}' was not found uniquely: defined in Program, {Owner}", failure.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AnOwnerMustBeNamed()
    {
        var program = Type("Program", Helpers);

        Assert.Throws<ArgumentNullException>(() => _resolver.Resolve([program], null!));
        Assert.Throws<ArgumentException>(() => _resolver.Resolve([program], " "));
    }

    private static TypeDefinitionModel Type(string assembly, string fullName)
    {
        var dot = fullName.LastIndexOf('.');
        return Type(assembly, fullName[..dot], fullName[(dot + 1)..]);
    }

    private static TypeDefinitionModel Type(string assembly, string @namespace, string name) =>
        new(new EntityKey(new AssemblyIdentity(assembly), 0x02000001), @namespace, name, false, [], []);
}
