// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class DefaultComparerCallRewriterTests
{
    [Theory]
    [InlineData(true, "string", false, "StringEqualityComparer")]
    [InlineData(true, "nullable", false, "NullableEqualityComparer`1")]
    [InlineData(true, "enum", false, "EnumEqualityComparer`1")]
    [InlineData(true, "value", true, "GenericEqualityComparer`1")]
    [InlineData(true, "reference", false, "ObjectEqualityComparer`1")]
    [InlineData(false, "nullable", false, "NullableComparer`1")]
    [InlineData(false, "enum", false, "EnumComparer`1")]
    [InlineData(false, "value", true, "GenericComparer`1")]
    [InlineData(false, "reference", false, "ObjectComparer`1")]
    public void SelectsTheClosedComparerAndPreservesCallLocation(bool equality, string kind,
        bool compatible, string expected)
    {
        var fixture = new Fixture(equality, kind, compatible);
        var body = Fixture.Body();

        var rewritten = fixture.Rewriter().Rewrite(body);

        Assert.NotSame(body, rewritten);
        var instruction = Assert.Single(rewritten.Instructions);
        Assert.Equal(CilOperation.NewObject, instruction.Operation);
        Assert.Equal(12, instruction.Offset);
        Assert.Equal(17, instruction.NextOffset);
        var constructor = Assert.IsType<CilOperand.MethodInstance>(instruction.Operand).Value;
        Assert.Equal("System.Collections.Generic." + expected, constructor.DeclaringType.ElementType?.FullName
            ?? constructor.DeclaringType.FullName);
        Assert.Equal(".ctor", constructor.Definition.Name);
        Assert.Equal(kind == "string" ? 0 : 1, constructor.DeclaringType.TypeArguments.Length);
        if (kind != "string")
            Assert.Equal(kind == "nullable" ? Fixture.Integer : fixture.Compared,
                Assert.Single(constructor.DeclaringType.TypeArguments));
        Assert.Equal(1, fixture.ConstructorResolutions);
    }

    [Theory]
    [InlineData("open")]
    [InlineData("owner")]
    [InlineData("unresolved")]
    [InlineData("method")]
    [InlineData("nongeneric")]
    [InlineData("arity")]
    [InlineData("noncall")]
    public void LeavesInapplicableCallsUnchangedWithoutConstructingAComparer(string reason)
    {
        var fixture = new Fixture(true, reason == "open" ? "open" : "reference", false);
        if (reason == "owner") fixture.OwnerName = "Fixture.Other`1";
        if (reason == "unresolved") fixture.Target = null;
        if (reason == "method") fixture.Target = fixture.Target! with
        { Definition = fixture.Target.Definition with { Name = "Other" } };
        if (reason == "nongeneric") fixture.Target = fixture.Target! with
        { DeclaringType = fixture.Target.DeclaringType.ElementType! };
        if (reason == "arity") fixture.Target = fixture.Target! with
        { DeclaringType = CliTypeIdentity.GenericInstantiation(fixture.Target.DeclaringType.ElementType!, [Fixture.Integer, Fixture.Integer]) };
        var body = Fixture.Body(reason == "noncall" ? CilOperation.Nop : CilOperation.Call);

        Assert.Same(body, fixture.Rewriter().Rewrite(body));
        Assert.Equal(0, fixture.ConstructorResolutions);
        Assert.Empty(fixture.TypeLookups);
    }

    // A virtual call on what EqualityComparer<T>.Default returns becomes a direct call to the comparer's override. The
    // getter goes only where the override never reads its this: a body that reads it, or one the rewriter cannot
    // read, keeps the receiver the getter gives.
    [Theory]
    [InlineData("none", true)]
    [InlineData("reads", true)]
    [InlineData("ignores", false)]
    public void ADefaultComparersCallIsDirectAndKeepsAReceiverItsOverrideReads(string body, bool keepsReceiver)
    {
        var fixture = new Fixture(true, "reference", false);
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference);
        var comparer = fixture.Target!.DeclaringType;
        var getter = new MethodDefinitionModel(new(Fixture.Assembly, 0x06000010), Fixture.Owner, "get_Default", true,
            MethodSignatureModel.Create(CliValueKind.ManagedReference), 1);
        var declared = new MethodDefinitionModel(new(Fixture.Assembly, 0x06000011), Fixture.Owner, "Equals", false, signature, 1);
        fixture.Calls[0] = new(getter, comparer, [], getter.Signature);
        fixture.Calls[7] = new(declared, comparer, [], signature);
        fixture.Implementation = new(new(Fixture.Assembly, 0x06000012), new(Fixture.Assembly, 0x02000002), "Equals", false,
            signature, 1);
        fixture.CalleeBody = body switch
        {
            "none" => null,
            _ => new(fixture.Implementation, 2, [],
                [
                    new(0, 1, body == "reads" ? CilOperation.LoadArgument : CilOperation.LoadInt32,
                        body == "reads" ? new CilOperand.Index(0) : new CilOperand.ConstantI4(1)),
                    new(1, 2, CilOperation.Return, new CilOperand.None()),
                ]),
        };
        var caller = new MethodDefinitionModel(new(Fixture.Assembly, 0x06000002), Fixture.Owner, "Caller", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 1);
        var original = new CilMethodBody(caller, 3, [],
        [
            new(0, 5, CilOperation.Call, new CilOperand.None()),
            new(5, 6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(6, 7, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(7, 12, CilOperation.CallVirtual, new CilOperand.None()),
            new(12, 13, CilOperation.Return, new CilOperand.None()),
        ]);

        var rewritten = fixture.Rewriter().Rewrite(original);

        Assert.Same(original, fixture.Rewriter(devirtualize: false).Rewrite(original));
        var direct = Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[3].Operand).Value;
        Assert.Equal((CilOperation.Call, 0x06000012), (rewritten.Instructions[3].Operation, direct.Definition.Key.MetadataToken));
        Assert.Equal(keepsReceiver ? CilOperation.Call : CilOperation.LoadNull, rewritten.Instructions[0].Operation);
    }

    [Fact]
    public void TheSelectorRejectsAMissingMember() =>
        Assert.Throws<ArgumentNullException>(() =>
            new DefaultComparerSelector(new Fixture(true, "reference", false), new Fixture(true, "reference", false),
                new Fixture(true, "reference", false), new Fixture(true, "reference", false),
                new NullableTypeResolver()).Select(null!));

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var all = new Fixture(true, "reference", false);
        var consumers = new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(all)));
        var receivers = new FirstArgumentReadDetector(all);
        var entries = new NonFallthroughEntryFinder();

        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            null!, all, all, all, all, all, consumers, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), null!, all, all, all, all, consumers, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, null!, all, all, all, consumers, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, all, null!, all, all, consumers, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, all, all, null!, all, consumers, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, all, all, all, null!, consumers, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, all, all, all, all, null!, receivers, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, all, all, all, all, consumers, null!, entries, devirtualize: true));
        Assert.Throws<ArgumentNullException>(() => new DefaultComparerCallRewriter(
            Selector(all), all, all, all, all, all, consumers, receivers, null!, devirtualize: true));
    }

    private static DefaultComparerSelector Selector(Fixture all) => new(all, all, all, all, new NullableTypeResolver());

    private sealed class Fixture : ITypeDefinitionResolver, IMethodRepository, IMethodInstanceResolver,
        ITypeFinder, ICalledMethodResolver, ISymbolFormatter, ITypeRelationshipClassifier, IConstrainedCallTargetResolver,
        ICalleeMethodBodyReader
    {
        public static readonly AssemblyIdentity Assembly = new("comparer-tests");
        public static readonly EntityKey Owner = new(Assembly, 0x02000001);
        public static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        private readonly bool _enum;
        private readonly bool _compatible;
        private TypeDefinitionModel? _selected;
        public string OwnerName { get; set; }
        public CliTypeIdentity Compared { get; }
        public MethodInstanceModel? Target { get; set; }
        // The calls a body makes, by offset, where it is not the one Target names.
        public Dictionary<int, MethodInstanceModel> Calls { get; } = [];
        // The comparer's override of a call made on its default instance, and that override's body.
        public MethodDefinitionModel? Implementation { get; set; }
        public CilMethodBody? CalleeBody { get; set; }
        public List<string> TypeLookups { get; } = [];
        public int ConstructorResolutions { get; private set; }

        public Fixture(bool equality, string kind, bool compatible)
        {
            _enum = kind == "enum";
            _compatible = compatible;
            OwnerName = "System.Collections.Generic." + (equality ? "EqualityComparer`1" : "Comparer`1");
            Compared = kind switch
            {
                "open" => CliTypeIdentity.GenericParameter(false, 0),
                "string" => CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false),
                "nullable" => CliTypeIdentity.GenericInstantiation(
                    CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Integer]),
                _ => CliTypeIdentity.Named(Assembly, "Fixture", "Value", kind != "reference"),
            };
            var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
            var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), Owner,
                "CreateDefaultComparer", true, signature, 1);
            Target = new(definition, CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.Named(Assembly, "System.Collections.Generic", equality ? "EqualityComparer`1" : "Comparer`1", false),
                [Compared]), [], signature);
        }

        public DefaultComparerCallRewriter Rewriter(bool devirtualize = true) => new(
            new DefaultComparerSelector(this, this, this, this, new NullableTypeResolver()), this, this, this, this, this,
            new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(this))), new FirstArgumentReadDetector(this), new NonFallthroughEntryFinder(),
            devirtualize: devirtualize);
        // A callee body only where a test gives one, so a devirtualized call keeps its receiver otherwise.
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = null;
            return false;
        }
        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = CalleeBody;
            return body is not null;
        }
        public static CilMethodBody Body(CilOperation operation = CilOperation.Call) => new(
            new(new(Assembly, 0x06000002), Owner, "Caller", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            1, [], [new(12, 17, operation, new CilOperand.None())]);
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            Calls.TryGetValue(instruction.Offset, out var called) ? called : Target;
        public string Format(EntityKey key) => OwnerName;
        public string Format(MethodDefinitionModel method) => method.Name;
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(Owner, "Fixture", "Value", true, [], []) { IsEnum = _enum };
        public MethodDefinitionModel Resolve(ConstrainedCallTargetRequest request) =>
            Implementation ?? throw new InvalidOperationException("These bodies make no call on a default comparer.");
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Assert.Equal(Compared, candidate);
            Assert.Equal(Compared, Assert.Single(target.TypeArguments));
            return new(_compatible ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
        }
        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            TypeLookups.Add(fullName);
            var split = fullName.LastIndexOf('.');
            var definition = new TypeDefinitionModel(new(Assembly, 0x02000002), fullName[..split], fullName[(split + 1)..],
                false, [], [new(Assembly, 0x06000003), new(Assembly, 0x06000004), new(Assembly, 0x06000005), new(Assembly, 0x06000006)]);
            if (!fullName.StartsWith("System.I", StringComparison.Ordinal)) _selected = definition;
            return definition;
        }
        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, _selected!.Key,
            key.MetadataToken == 0x06000003 ? "Other" : ".ctor", key.MetadataToken == 0x06000004,
            key.MetadataToken == 0x06000005 ? MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4)
                : MethodSignatureModel.Create(CliValueKind.Void), 1);
        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken,
            string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            if (Implementation is { } implementation && implementation.Key.MetadataToken == metadataToken)
                return new(implementation, CliTypeIdentity.FromDefinition(_selected!), [], implementation.Signature);
            ConstructorResolutions++;
            var definition = GetMethod(new(source, metadataToken));
            Assert.Equal(0x06000006, metadataToken);
            return new(definition, CliTypeIdentity.FromDefinition(_selected!), [], definition.Signature);
        }
    }
}
