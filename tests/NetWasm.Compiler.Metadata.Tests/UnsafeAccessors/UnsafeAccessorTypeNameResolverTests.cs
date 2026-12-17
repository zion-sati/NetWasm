// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors;

public sealed class UnsafeAccessorTypeNameResolverTests
{
    private static readonly AssemblyIdentity CoreLibrary = new("NetWasm.CoreLib");
    private static readonly AssemblyIdentity Claims = new("System.Security.Claims");
    private static readonly AssemblyIdentity Application = new("Application");
    private static readonly TypeDefinitionModel Principal = Type(Claims, "System.Security.Principal", "GenericPrincipal");
    private static readonly TypeDefinitionModel Local = Type(Application, "App", "Hidden");
    private static readonly TypeDefinitionModel Nested = Type(Application, "App", "Outer+Inner");
    private static readonly TypeDefinitionModel CoreType = Type(CoreLibrary, "System", "Shared");
    private static readonly TypeDefinitionModel Shadow = Type(Application, "System", "Shared");
    private static readonly TypeDefinitionModel Generic = Type(Application, "App", "Generic`1") with { GenericArity = 1 };
    private static readonly TypeDefinitionModel Pair = Type(Application, "App", "Pair`2") with { GenericArity = 2 };
    private static readonly TypeDefinitionModel NestedGeneric = Type(Application, "App", "Outer`1+Inner") with { GenericArity = 1 };
    private static readonly CliTypeIdentity TypeVariable = CliTypeIdentity.GenericParameter(false, 0);
    private static readonly UnsafeAccessorTypeNameScope GenericScope = new(Application) { TypeArity = 2, MethodArity = 1 };

    [Theory]
    [InlineData("System.Security.Principal.GenericPrincipal, System.Security.Claims")]
    [InlineData("System.Security.Principal.GenericPrincipal, System.Security.Claims, Version=11.0.0.0, Culture=neutral")]
    [InlineData(" System.Security.Principal.GenericPrincipal,  System.Security.Claims")]
    public void AssemblyQualifiedNamesResolveInThatAssembly(string name) =>
        Assert.Equal(Identity(Principal), Resolver().Resolve(name, new(Application)).Type);

    [Fact]
    public void UnqualifiedNamesResolveInTheAccessorsAssemblyThenCoreLib()
    {
        Assert.Equal(Identity(Local), Resolver().Resolve("App.Hidden", new(Application)).Type);
        Assert.Equal(Identity(Nested), Resolver().Resolve("App.Outer+Inner", new(Application)).Type);
        Assert.Equal(Identity(Shadow), Resolver().Resolve("System.Shared", new(Application)).Type);
        Assert.Equal(Identity(CoreType), Resolver().Resolve("System.Shared", new(Claims)).Type);
    }

    // A named assembly that forwards the type names the assembly it forwards to, as .NET's System.Runtime forwards to the
    // core library: desktop .NET resolves "System.Text.StringBuilder, System.Runtime". A type the assembly does not
    // forward still fails to load. A reference assembly alias maps the name as it maps a metadata type reference's.
    [Theory]
    [InlineData("System.Security.Principal.GenericPrincipal, Facade", true)]
    [InlineData("System.Security.Principal.GenericPrincipal, Facade, Version=10.0.0.0, Culture=neutral", true)]
    [InlineData("System.Security.Principal.GenericPrincipal[], Facade", true)]
    [InlineData("App.Hidden, Facade", false)]
    [InlineData("System.Security.Principal.GenericPrincipal, Alias", true)]
    public void ANamedAssemblyFollowsItsTypeForwarders(string name, bool resolves)
    {
        var aliases = new AssemblyIdentityAliases(
            System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("Alias", Claims.Name),
            System.Collections.Immutable.ImmutableDictionary<(AssemblyIdentity, string), AssemblyIdentity>.Empty
                .Add((new("Facade"), "System.Security.Principal.GenericPrincipal"), Claims));
        var resolver = new UnsafeAccessorTypeNameResolver([Principal, Local], CoreLibrary, new Arguments(),
            new Dictionary<AssemblyIdentity, AssemblyIdentityAliases> { [Application] = aliases });
        var resolved = resolver.Resolve(name, new(Application));
        if (resolves)
        {
            Assert.Equal(Identity(Principal), name.Contains("[]") ? resolved.Type!.ElementType : resolved.Type);
        }
        else
        {
            Assert.Equal(UnsafeAccessorFailure.TypeLoad, resolved.Failure);
        }
    }

    // An assembly the program lacks fails as the CLR's load of a missing file does, before the type is looked for; the
    // CLR binds a simple name in any case, and names its core library System.Private.CoreLib.
    [Theory]
    [InlineData("System.Security.Principal.GenericPrincipal, Other")]
    [InlineData("App.Hidden, Other")]
    [InlineData("App.Hidden[], Other")]
    [InlineData("App.Hidden, Applications")]
    public void AnAssemblyTheProgramLacksIsAMissingFile(string name)
    {
        var result = Resolver().Resolve(name, new(Application));
        Assert.Null(result.Type);
        Assert.Equal(UnsafeAccessorFailure.FileNotFound, result.Failure);
    }

    [Theory]
    [InlineData("System.Security.Principal.GenericPrincipal, SYSTEM.SECURITY.CLAIMS", "Principal")]
    [InlineData("App.Hidden, application", "Local")]
    [InlineData("System.Shared, System.Private.CoreLib", "CoreType")]
    [InlineData("System.Shared, netwasm.corelib", "CoreType")]
    public void AnAssemblyNameMatchesInAnyCaseAndDesktopsCoreLibraryNameIsCoreLibs(string name, string type) =>
        Assert.Equal(type switch
        {
            "Principal" => Identity(Principal),
            "Local" => Identity(Local),
            _ => Identity(CoreType),
        }, Resolver().Resolve(name, new(Application)).Type);

    // Assemblies the program knows only as an alias or as one that forwards types are still the program's.
    [Theory]
    [InlineData("App.Hidden, FACADE", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Hidden, alias", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Hidden, Elsewhere", (int)UnsafeAccessorFailure.FileNotFound)]
    [InlineData("App.Missing, Application", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Missing, System.Private.CoreLib", (int)UnsafeAccessorFailure.TypeLoad)]
    public void AliasesAndForwardingAssembliesAreKnown(string name, int failure)
    {
        var aliases = new AssemblyIdentityAliases(
            System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("Alias", Claims.Name),
            System.Collections.Immutable.ImmutableDictionary<(AssemblyIdentity, string), AssemblyIdentity>.Empty
                .Add((new("Facade"), "System.Security.Principal.GenericPrincipal"), Claims));
        var resolver = new UnsafeAccessorTypeNameResolver([Principal, Local], CoreLibrary, new Arguments(),
            new Dictionary<AssemblyIdentity, AssemblyIdentityAliases> { [Application] = aliases });
        Assert.Equal((UnsafeAccessorFailure)failure, resolver.Resolve(name, new(Application)).Failure);
    }

    // The CLR fails to load a type its parser accepts but the program does not define, including a byref of a byref, an
    // array or pointer of a byref and a name whose space the parser keeps; an empty name fails to load rather than
    // failing as an argument.
    [Theory]
    [InlineData("System.Security.Principal.GenericPrincipal")]
    [InlineData("App.Missing, Application")]
    [InlineData("App.Missing[]")]
    [InlineData("App.Hidden ")]
    [InlineData("App.Hidden&&")]
    [InlineData("App.Hidden&[]")]
    [InlineData("App.Hidden&*")]
    [InlineData("")]
    public void NamesThatTheProgramDoesNotDefineFailToLoad(string name)
    {
        var result = Resolver().Resolve(name, new(Application));
        Assert.Null(result.Type);
        Assert.Equal(UnsafeAccessorFailure.TypeLoad, result.Failure);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("App.Hidden[")]
    [InlineData("App.Hidden, ")]
    public void NamesTheParserRejectsAreInvalidArguments(string name)
    {
        var result = Resolver().Resolve(name, new(Application));
        Assert.Null(result.Type);
        Assert.Equal(UnsafeAccessorFailure.Argument, result.Failure);
    }

    [Fact]
    public void ByRefPointerAndArrayNamesResolveToThoseShapesOfTheNamedType()
    {
        var hidden = Identity(Local);
        Assert.Equal(CliTypeIdentity.ManagedByReference(hidden), Resolver().Resolve("App.Hidden&", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.UnmanagedPointer(hidden), Resolver().Resolve("App.Hidden*", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.ManagedByReference(CliTypeIdentity.UnmanagedPointer(hidden)),
            Resolver().Resolve("App.Hidden*&", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.SzArray(hidden), Resolver().Resolve("App.Hidden[], Application", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.Array(hidden, 1), Resolver().Resolve("App.Hidden[*]", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.Array(hidden, 3), Resolver().Resolve("App.Hidden[,,]", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.SzArray(CliTypeIdentity.Array(hidden, 2)),
            Resolver().Resolve("App.Hidden[,][]", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.ManagedByReference(CliTypeIdentity.SzArray(Identity(Principal))),
            Resolver().Resolve("System.Security.Principal.GenericPrincipal[]&, System.Security.Claims", new(Application)).Type);
    }

    // "!N" and "!!N" name the accessor's class and method type parameters when the name has no assembly: an index of
    // digits only, within their count (TypeNameResolver.GetSimpleType, uint.TryParse with NumberStyles.None).
    [Theory]
    [InlineData("!0", false, 0)]
    [InlineData("!1", false, 1)]
    [InlineData("!00", false, 0)]
    [InlineData("!!0", true, 0)]
    // Type.GetType reads the index from the outermost name and ignores the names nested in it.
    [InlineData("!1+Inner", false, 1)]
    public void TypeParameterNamesNameTheAccessorsTypeParameters(string name, bool method, int index)
    {
        var variable = CliTypeIdentity.GenericParameter(method, index);
        Assert.Equal(variable, Resolver().Resolve(name, GenericScope).Type);
        Assert.Equal(CliTypeIdentity.SzArray(variable), Resolver().Resolve(name + "[]", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.ManagedByReference(variable), Resolver().Resolve(name + "&", GenericScope).Type);
    }

    [Theory]
    [InlineData("!2")]
    [InlineData("!!1")]
    [InlineData("!-0")]
    [InlineData("!+0")]
    [InlineData("!")]
    [InlineData("!!")]
    [InlineData("!x")]
    [InlineData("!4294967295")]
    [InlineData("!4294967296")]
    [InlineData("!0, Application")]
    [InlineData("!0+Inner, Application")]
    public void TypeParameterNamesOutsideTheScopeFailToLoad(string name)
    {
        var result = Resolver().Resolve(name, GenericScope);
        Assert.Null(result.Type);
        Assert.Equal(UnsafeAccessorFailure.TypeLoad, result.Failure);
        Assert.Equal(UnsafeAccessorFailure.TypeLoad, Resolver().Resolve("!0", new(Application)).Failure);
        Assert.Equal(UnsafeAccessorFailure.TypeLoad, Resolver().Resolve("!!0", new(Application) { TypeArity = 1 }).Failure);
    }

    // A constructed name instantiates its definition with its arguments, each resolved with its own assembly; a
    // definition named without arguments is its instantiation over the accessor's class type parameters.
    [Fact]
    public void ConstructedNamesInstantiateTheirDefinition()
    {
        var generic = Identity(Generic);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(generic, [Identity(Shadow)]),
            Resolver().Resolve("App.Generic`1[[System.Shared]]", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(generic, [Identity(CoreType)]),
            Resolver().Resolve("App.Generic`1[[System.Shared, NetWasm.CoreLib]], Application", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(generic, [TypeVariable]),
            Resolver().Resolve("App.Generic`1[[!0]]", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(generic, [TypeVariable]),
            Resolver().Resolve("App.Generic`1", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Identity(Pair),
                [CliTypeIdentity.GenericParameter(false, 1), CliTypeIdentity.GenericParameter(true, 0)]),
            Resolver().Resolve("App.Pair`2[[!1],[!!0]]", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Identity(Pair), [TypeVariable, CliTypeIdentity.GenericParameter(false, 1)]),
            Resolver().Resolve("App.Pair`2", new(Application)).Type);
        Assert.Equal(CliTypeIdentity.SzArray(CliTypeIdentity.GenericInstantiation(generic,
                [CliTypeIdentity.GenericInstantiation(generic, [CliTypeIdentity.SzArray(TypeVariable)])])),
            Resolver().Resolve("App.Generic`1[[App.Generic`1[[!0[]]]]][]", GenericScope).Type);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Identity(NestedGeneric), [Identity(Local)]),
            Resolver().Resolve("App.Outer`1+Inner[[App.Hidden]]", GenericScope).Type);
    }

    // MakeGenericType's order: the definition and then each argument resolve, and then a definition that is not
    // generic fails, then the argument count, then an argument no instantiation takes, then the constraints.
    [Theory]
    [InlineData("App.Missing[[App.Hidden&]]", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Hidden[[App.Missing]]", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Hidden[[App.Hidden, Nowhere]]", (int)UnsafeAccessorFailure.FileNotFound)]
    [InlineData("App.Generic`1[[!3]]", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Hidden[[!0]]", (int)UnsafeAccessorFailure.InvalidOperation)]
    [InlineData("!0[[App.Hidden]]", (int)UnsafeAccessorFailure.InvalidOperation)]
    [InlineData("!3[[App.Hidden]]", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Generic`1[[!0],[!0]]", (int)UnsafeAccessorFailure.Argument)]
    [InlineData("App.Pair`2[[!0]]", (int)UnsafeAccessorFailure.Argument)]
    [InlineData("App.Pair`2[[App.Hidden&],[App.Missing]]", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Generic`1[[App.Hidden&]]", (int)UnsafeAccessorFailure.Argument)]
    [InlineData("App.Generic`1[[App.Hidden*]]", (int)UnsafeAccessorFailure.Argument)]
    [InlineData("App.Generic`1[[App.Hidden&&]]", (int)UnsafeAccessorFailure.TypeLoad)]
    [InlineData("App.Generic`1[[App.Generic`1[[App.Hidden&]]]]", (int)UnsafeAccessorFailure.Argument)]
    public void ConstructedNamesFailInMakeGenericTypesOrder(string name, int failure)
    {
        var result = Resolver().Resolve(name, GenericScope);
        Assert.Null(result.Type);
        Assert.Equal((UnsafeAccessorFailure)failure, result.Failure);
    }

    [Fact]
    public void ArgumentsThatBreakAConstraintAreInvalid()
    {
        var arguments = new Arguments { Admit = false };
        var resolver = new UnsafeAccessorTypeNameResolver([Local, Generic], CoreLibrary, arguments);
        var accessor = new MethodDefinitionModel(new(Application, 0x06000001), new(Application, 0x02000002), "Access", true,
            MethodSignatureModel.Create(CliValueKind.Void), 0);
        var scope = GenericScope with { Accessor = accessor };

        Assert.Equal(UnsafeAccessorFailure.Argument, resolver.Resolve("App.Generic`1[[!!0]]", scope).Failure);
        Assert.Equal(UnsafeAccessorFailure.Argument, resolver.Resolve("App.Generic`1[[App.Generic`1[[App.Hidden]]]]", scope).Failure);
        var (definition, checkedArguments, checkedScope) = arguments.Checks[0];
        Assert.Same(Generic, definition);
        Assert.Equal([CliTypeIdentity.GenericParameter(true, 0)], checkedArguments);
        Assert.Same(scope, checkedScope);
        // The inner instantiation fails first, so the outer one is never checked.
        Assert.Equal(2, arguments.Checks.Count);
        Assert.Equal([Identity(Local)], arguments.Checks[1].Arguments);
    }

    [Fact]
    public void DuplicateDefinitionsKeepTheFirst()
    {
        var duplicate = Type(Application, "App", "Hidden");
        var resolver = new UnsafeAccessorTypeNameResolver([Local, duplicate], CoreLibrary, new Arguments());
        Assert.Equal(Identity(Local), resolver.Resolve("App.Hidden", new(Application)).Type);
    }

    [Fact]
    public void InvalidInputsFailAtTheBoundary()
    {
        Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorTypeNameResolver(null!, CoreLibrary, new Arguments()));
        Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorTypeNameResolver([], CoreLibrary, null!));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve("App.Hidden", null!));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!, new(Application)));
        Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorNamedType(null!));
    }

    // Through the contract, as the target resolver uses it.
    private static IUnsafeAccessorTypeNameResolver Resolver() =>
        Assert.IsAssignableFrom<IUnsafeAccessorTypeNameResolver>(
            new UnsafeAccessorTypeNameResolver([Principal, Local, Nested, CoreType, Shadow, Generic, Pair, NestedGeneric], CoreLibrary,
                new Arguments()));

    private static CliTypeIdentity Identity(TypeDefinitionModel type) => CliTypeIdentity.FromDefinition(type);

    private sealed class Arguments : IUnsafeAccessorGenericArgumentValidator
    {
        internal bool Admit { get; init; } = true;
        internal List<(TypeDefinitionModel Definition, ImmutableArray<CliTypeIdentity> Arguments, UnsafeAccessorTypeNameScope Scope)> Checks { get; } = [];

        public bool Admits(TypeDefinitionModel definition, ImmutableArray<CliTypeIdentity> arguments,
            UnsafeAccessorTypeNameScope scope)
        {
            Checks.Add((definition, arguments, scope));
            return Admit;
        }
    }

    private static TypeDefinitionModel Type(AssemblyIdentity assembly, string ns, string name) =>
        new(new(assembly, 0x02000001), ns, name, false, [], []);
}
