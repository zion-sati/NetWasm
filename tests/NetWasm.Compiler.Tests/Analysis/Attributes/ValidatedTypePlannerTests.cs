// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Attributes;

public sealed class ValidatedTypePlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("ValidatedTypeTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Validation = Type("ValidationAttribute");
    private static readonly CliTypeIdentity Display = Type("DisplayAttribute");
    private static readonly CliTypeIdentity Required = Type("RequiredAttribute");
    private static readonly CliTypeIdentity Several = Type("SeveralAttribute");
    private static readonly CliTypeIdentity OwnOnly = Type("OwnOnlyAttribute");
    private static readonly CliTypeIdentity Unrelated = Type("UnrelatedAttribute");

    private readonly Metadata _metadata = new();

    [Fact]
    public void ListsWhatCarriesAnAttributeApartFromTheRest()
    {
        var model = _metadata.Define("Model");
        _metadata.Property(model, "Id", Required);
        _metadata.Property(model, "Title", Display);
        _metadata.Property(model, "Plain");
        _metadata.Property(model, "Noted", Unrelated);

        var plan = Plan(model)!;

        Assert.Same(model, plan.Type);
        Assert.Null(plan.Failure);
        Assert.Empty(plan.Attributes);
        Assert.Equal(["Id", "Title"], plan.Properties.Select(property => property.Name));
        Assert.Equal([[Required], [Display]], plan.Properties.Select(property => Types(property.Attributes)));
        // Only a property that carries a ValidationAttribute has its value read.
        Assert.Equal("get_Id", plan.Properties[0].Getter!.Definition.Name);
        Assert.Null(plan.Properties[1].Getter);
        Assert.Equal([new("Plain", Int32), new("Noted", Int32)], plan.Unattributed);
    }

    [Fact]
    public void PlansTheTypesOwnAttributes()
    {
        var model = _metadata.Define("Model");
        _metadata.OnType[model] = [Attribute(Required, 1)];

        var plan = Plan(model)!;

        Assert.Equal([Required], Types(plan.Attributes));
        Assert.Empty(plan.Properties);
        Assert.Equal([(model, Validation, true, false)], _metadata.Selected);
    }

    [Fact]
    public void PlansNothingForATypeWithoutThem()
    {
        var model = _metadata.Define("Model");
        _metadata.Property(model, "Plain", Unrelated);

        Assert.Null(Plan(model));
        Assert.Null(Plan(_metadata.Define("Empty")));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PlansNoTypeWithoutInstances(bool isInterface, bool isAbstract)
    {
        var type = _metadata.Define("Model", change: definition => definition with { IsInterface = isInterface, IsAbstract = isAbstract });
        _metadata.Property(type, "Id", Required);

        Assert.Null(Plan(type));
    }

    [Fact]
    public void PlansNoOpenOrConstructedShape()
    {
        var open = _metadata.Define("Open`1", change: definition => definition with { GenericArity = 1 });
        _metadata.Property(open, "Id", Required);

        Assert.Null(Plan(open));
        Assert.Null(Plan(CliTypeIdentity.SzArray(open)));
        Assert.Null(Plan(Int32));
    }

    [Fact]
    public void ReadsAPropertyOfAnInstantiationWithItsArguments()
    {
        var open = _metadata.Define("Box`1", change: definition => definition with { GenericArity = 1 });
        var closed = CliTypeIdentity.GenericInstantiation(open, [Int32]);
        _metadata.Alias(closed, open);
        _metadata.Typed(open, "Value", CliTypeIdentity.GenericParameter(method: false, 0), Required);
        _metadata.Typed(open, "Other", CliTypeIdentity.GenericParameter(method: false, 0));

        var plan = Plan(closed)!;

        Assert.Equal(Int32, Assert.Single(plan.Properties).PropertyType);
        Assert.Equal(Int32, Assert.Single(plan.Unattributed).PropertyType);
        Assert.All(_metadata.Contexts, context => Assert.Equal([Int32], context.TypeArguments));
        Assert.Equal([Int32], _metadata.GetterContext!.Value.TypeArguments);
    }

    [Fact]
    public void ListsOnlyThePublicInstancePropertiesWithAGetterAndNoIndex()
    {
        var model = _metadata.Define("Model");
        _metadata.Property(model, "Id", Required);
        _metadata.Changed(model, "Hidden", getter: method => method with { IsPublic = false });
        _metadata.Changed(model, "Shared", getter: method => method with { IsStatic = true });
        _metadata.Changed(model, "WriteOnly", change: property => property with { Getter = null });
        _metadata.Changed(model, "Item", change: property => property with { IndexParameterTypes = [Int32] });

        var plan = Plan(model)!;

        Assert.Equal("Id", Assert.Single(plan.Properties).Name);
        Assert.Empty(plan.Unattributed);
    }

    [Fact]
    public void ListsTheMostDerivedDeclarationOfEachNameFirst()
    {
        var root = _metadata.Define("Root");
        var model = _metadata.Define("Model", root);
        _metadata.Property(root, "Id", Required);
        _metadata.Property(root, "Inherited", Required);
        _metadata.Property(model, "Own", Required);
        _metadata.Typed(model, "Id", CliTypeIdentity.Primitive("i8", CliValueKind.I8), Required);

        var plan = Plan(model)!;

        Assert.Equal(["Own", "Id", "Inherited"], plan.Properties.Select(property => property.Name));
        Assert.Equal(CliValueKind.I8, plan.Properties[1].PropertyType.StackKind);
    }

    [Fact]
    public void MergesTheAttributesOfEachDeclarationOfAName()
    {
        var root = _metadata.Define("Root");
        var model = _metadata.Define("Model", root);
        _metadata.Usages[Several] = new AttributeUsage(Inherited: true, AllowMultiple: true);
        _metadata.Usages[OwnOnly] = new AttributeUsage(Inherited: false, AllowMultiple: false);
        var inherited = _metadata.Property(root, "Id", Several, Required, OwnOnly);
        var own = _metadata.Property(model, "Id", Several, Required, OwnOnly);

        Plan(model);

        // The base's come first, a base's own-only one not at all; a later one of a type takes the earlier one's place
        // unless the type allows several.
        Assert.Equal([inherited[0], own[1], own[0], own[2]], _metadata.Constructed);
    }

    [Fact]
    public void KeepsTheReasonATypesAttributesCannotBeBuilt()
    {
        var model = _metadata.Define("Model");
        _metadata.Property(model, "Id", Required);
        _metadata.Property(model, "Plain");
        _metadata.Failure = "no constructor";

        var plan = Plan(model)!;

        Assert.Same(model, plan.Type);
        Assert.Equal("no constructor", plan.Failure);
        Assert.True(plan.Attributes.IsEmpty && plan.Properties.IsEmpty && plan.Unattributed.IsEmpty);
    }

    [Fact]
    public void RequiresAType() => Assert.Throws<ArgumentNullException>(() => Plan(null!));

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: false);

    private static CustomAttributeDescriptor Attribute(CliTypeIdentity type, int token) =>
        new(Assembly, 0x0C000000 + token, 0x06000001, type, new CliGenericContext([], []));

    private static IEnumerable<CliTypeIdentity> Types(ImmutableArray<AttributeConstructionPlan> attributes) =>
        attributes.Select(attribute => attribute.AttributeType);

    private ValidatedTypePlan? Plan(CliTypeIdentity type) => new ValidatedTypePlanner(_metadata.Declared, _metadata, _metadata, _metadata,
        _metadata, _metadata, _metadata, _metadata, _metadata, _metadata, Validation, Display).Plan(type);

    private sealed class Metadata : IPropertyAttributeDescriptorReader, IAttributeMatchSelector, IAttributeConstructionPlanner,
        IAttributeUsageReader, IAttributeTypeFilter, IBaseTypeResolver, ITypeDefinitionResolver, IMethodRepository, IMethodInstanceResolver
    {
        private readonly Dictionary<CliTypeIdentity, TypeDefinitionModel> _types = [];
        private readonly Dictionary<CliTypeIdentity, CliTypeIdentity> _bases = [];
        private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];
        private readonly Dictionary<EntityKey, ImmutableArray<CustomAttributeDescriptor>> _attributes = [];
        private int _tokens;

        public Dictionary<EntityKey, ImmutableArray<PropertyDefinitionModel>> Declared { get; } = [];

        public Dictionary<CliTypeIdentity, ImmutableArray<CustomAttributeDescriptor>> OnType { get; } = [];

        public Dictionary<CliTypeIdentity, AttributeUsage> Usages { get; } = [];

        public List<(CliTypeIdentity, CliTypeIdentity, bool, bool)> Selected { get; } = [];

        public List<CliGenericContext> Contexts { get; } = [];

        public List<CustomAttributeDescriptor> Constructed { get; } = [];

        public CliGenericContext? GetterContext { get; private set; }

        public string? Failure { get; set; }

        public CliTypeIdentity Define(string name, CliTypeIdentity? parent = null, Func<TypeDefinitionModel, TypeDefinitionModel>? change = null)
        {
            var type = Type(name);
            var definition = new TypeDefinitionModel(new EntityKey(Assembly, 0x02000000 + ++_tokens), "Test", name, false, [], []);
            _types.Add(type, change?.Invoke(definition) ?? definition);
            if (parent is not null) _bases.Add(type, parent);
            return type;
        }

        public void Alias(CliTypeIdentity constructed, CliTypeIdentity definition) => _types.Add(constructed, _types[definition]);

        public ImmutableArray<CustomAttributeDescriptor> Property(CliTypeIdentity owner, string name, params CliTypeIdentity[] attributes) =>
            Property(owner, name, Int32, null, null, attributes);

        public void Typed(CliTypeIdentity owner, string name, CliTypeIdentity type, CliTypeIdentity? attribute = null) =>
            Property(owner, name, type, null, null, attribute is null ? [] : [attribute]);

        // A property that carries a ValidationAttribute, its getter or declaration changed.
        public void Changed(CliTypeIdentity owner, string name,
            Func<MethodDefinitionModel, MethodDefinitionModel>? getter = null,
            Func<PropertyDefinitionModel, PropertyDefinitionModel>? change = null) =>
            Property(owner, name, Int32, getter, change, [Required]);

        private ImmutableArray<CustomAttributeDescriptor> Property(CliTypeIdentity owner, string name, CliTypeIdentity type,
            Func<MethodDefinitionModel, MethodDefinitionModel>? getter, Func<PropertyDefinitionModel, PropertyDefinitionModel>? change,
            CliTypeIdentity[] attributes)
        {
            var key = _types[owner].Key;
            var method = new MethodDefinitionModel(new EntityKey(Assembly, 0x06000000 + ++_tokens), key, $"get_{name}", false,
                new MethodSignatureModel(type, []), 1)
            { IsPublic = true };
            method = getter?.Invoke(method) ?? method;
            _methods.Add(method.Key, method);
            var property = new PropertyDefinitionModel(new EntityKey(Assembly, 0x17000000 + ++_tokens), key, name, type, [], method.Key, null);
            property = change?.Invoke(property) ?? property;
            Declared[key] = Declared.GetValueOrDefault(key, []).Add(property);
            return _attributes[property.Key] = [.. attributes.Select(attribute => Attribute(attribute, ++_tokens))];
        }

        public ImmutableArray<CustomAttributeDescriptor> Read(EntityKey declaration, CliGenericContext context)
        {
            Contexts.Add(context);
            return _attributes[declaration];
        }

        public ImmutableArray<CustomAttributeDescriptor> Select(CliTypeIdentity target, CliTypeIdentity filter, bool inherit, bool existenceOnly)
        {
            Selected.Add((target, filter, inherit, existenceOnly));
            return OnType.GetValueOrDefault(target, []);
        }

        public AttributeConstructionPlan Plan(CustomAttributeDescriptor attribute)
        {
            if (Failure is not null) throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata, Failure));
            Constructed.Add(attribute);
            return new(attribute.AttributeType, null!, [], []);
        }

        public AttributeUsage Read(CliTypeIdentity attributeType) =>
            Usages.GetValueOrDefault(attributeType, new AttributeUsage(Inherited: true, AllowMultiple: false));

        public bool Matches(CliTypeIdentity attributeType, CliTypeIdentity filter)
        {
            Assert.Same(Validation, filter);
            return attributeType != Display && attributeType != Unrelated;
        }

        public CliTypeIdentity? Resolve(CliTypeIdentity type) => _bases.GetValueOrDefault(type);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => _types[identity];

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            GetterContext = genericContext;
            var method = _methods[new EntityKey(source, metadataToken)];
            return new(method, Type("Owner"), [], method.Signature);
        }
    }
}
