// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats;

// string.Format writes a value as its ToString() only where no object of its type can be IFormattable.
public sealed class ToStringOnlyTypeClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Formats");
    private static readonly CliTypeIdentity Formattable = CliTypeIdentity.Named(Assembly, "System", "IFormattable", false);

    [Fact]
    public void AStringIsWrittenAsItIsAndAnObjectMayBeAnything()
    {
        var program = new Program();
        Assert.True(program.IsToStringOnly(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)));
        Assert.False(program.IsToStringOnly(CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false)));
        Assert.Throws<ArgumentNullException>(() => program.IsToStringOnly(null!));
    }

    [Fact]
    public void AValueTypeAnArrayAnInterfaceAndAFormattableClassAreNot()
    {
        var program = new Program();
        Assert.False(program.IsToStringOnly(CliTypeIdentity.Named(Assembly, "Fixture", "Value", true)));
        Assert.False(program.IsToStringOnly(CliTypeIdentity.SzArray(program.Class("Element"))));
        Assert.False(program.IsToStringOnly(program.Class("IThing", isInterface: true)));
        Assert.False(program.IsToStringOnly(program.Class("Money", formattable: true)));
    }

    [Fact]
    public void ASealedClassIsAnsweredWithoutTheProgram()
    {
        var program = new Program();
        var type = program.Class("Sealed", isSealed: true);
        program.Class("Money", formattable: true);

        Assert.True(program.IsToStringOnly(type));
        Assert.Equal(0, program.Indexed);
    }

    // The program is read once, for the first class that another may derive from.
    [Fact]
    public void AnOpenClassIsWhereNothingDerivedFromItIsFormattable()
    {
        var program = new Program();
        var plain = program.Class("Plain");
        var root = program.Class("Root");
        var middle = program.Class("Middle", basedOn: root);
        program.Class("Price", formattable: true, basedOn: middle);
        program.Class("Cost", formattable: true, basedOn: middle);

        Assert.True(program.IsToStringOnly(plain));
        Assert.False(program.IsToStringOnly(root));
        Assert.False(program.IsToStringOnly(middle));
        Assert.True(program.IsToStringOnly(plain));
        Assert.Equal(5, program.Indexed);
    }

    // Two callers may index the program at once: the first index stays.
    [Fact]
    public void AnIndexBuiltMeanwhileIsKept()
    {
        var program = new Program();
        var plain = program.Class("Plain");
        var root = program.Class("Root");
        program.Class("Price", formattable: true, basedOn: root);
        program.Meanwhile = () => Assert.False(program.IsToStringOnly(root));

        Assert.True(program.IsToStringOnly(plain));
        Assert.False(program.IsToStringOnly(root));
    }

    private sealed class Program : ITypeDefinitionResolver, ITypeIdentityResolver, IBaseTypeResolver, IImplementedInterfaceResolver
    {
        private readonly List<(TypeDefinitionModel Definition, CliTypeIdentity Identity, bool Formattable, CliTypeIdentity? Base)> _types = [];
        private ToStringOnlyTypeClassifier? _classifier;

        // How many of the program's types were read to index it.
        public int Indexed { get; private set; }

        // Runs once, while the program is being indexed.
        public Action? Meanwhile { get; set; }

        public CliTypeIdentity Class(
            string name, bool formattable = false, bool isSealed = false, bool isInterface = false, CliTypeIdentity? basedOn = null)
        {
            var identity = CliTypeIdentity.Named(Assembly, "Fixture", name, false);
            var key = new EntityKey(Assembly, 0x02000001 + _types.Count);
            _types.Add((new(key, "Fixture", name, false, [], []) { IsSealed = isSealed, IsInterface = isInterface }, identity, formattable, basedOn));
            return identity;
        }

        public bool IsToStringOnly(CliTypeIdentity type) =>
            (_classifier ??= new([.. _types.Select(static type => type.Definition)], this, this, this, this)).IsToStringOnly(type);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => _types.Single(type => type.Identity == identity).Definition;

        public CliTypeIdentity GetTypeIdentity(EntityKey type)
        {
            Indexed++;
            var meanwhile = Meanwhile;
            Meanwhile = null;
            meanwhile?.Invoke();
            return _types.Single(candidate => candidate.Definition.Key == type).Identity;
        }

        public CliTypeIdentity? Resolve(CliTypeIdentity type) => _types.Single(candidate => candidate.Identity == type).Base;

        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type) =>
            _types.Any(candidate => candidate.Identity == type && candidate.Formattable) ? [Formattable] : [];
    }
}
