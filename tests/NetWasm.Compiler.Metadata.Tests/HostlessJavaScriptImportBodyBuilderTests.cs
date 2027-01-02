// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests;

// The throwing body is built only for NetWasm's own JSImport where no JavaScript host runs the program: a bodyless
// method that needs one. It calls the core library's parameterless JSBindingSupport.Unsupported, found once, and throws
// what it returns. A method with a body, the core library's marked members and a library's generated imports among
// them, never comes here (JavaScriptInteropWithoutHostCompilationTests compiles and runs the body).
public sealed class HostlessJavaScriptImportBodyBuilderTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly EntityKey SupportKey = new(CoreLib, 0x02000001);

    [Fact]
    public void TheBodyThrowsWhatTheParameterlessUnsupportedReturns()
    {
        var source = new Source();
        var builder = new HostlessJavaScriptImportBodyBuilder(source, null!, source);
        var import = Instance(MetadataActorTestData.Method with { RequiresJavaScriptHost = true });

        var body = builder.Build(import);
        var again = builder.Build(import);

        Assert.Same(import, body.MethodInstance);
        Assert.Same(import.Definition, body.Method);
        Assert.Equal([CilOperation.Call, CilOperation.Throw], body.Instructions.Select(static instruction => instruction.Operation));
        var call = Assert.IsType<CilOperand.MethodInstance>(body.Instructions[0].Operand).Value;
        Assert.Equal(new EntityKey(CoreLib, 0x06000003), call.Definition.Key);
        Assert.Equal(CliTypeIdentity.FromDefinition(Source.Support), call.DeclaringType);
        Assert.Same(call, Assert.IsType<CilOperand.MethodInstance>(again.Instructions[0].Operand).Value);
        Assert.Equal(1, source.Lookups);
    }

    // NetWasm's own import that nothing binds carries its declaration as an unbound import, so the interop validators
    // still check it; it gets the same body.
    [Fact]
    public void AnUnboundImportGetsTheSameBody()
    {
        var source = new Source();
        var builder = new HostlessJavaScriptImportBodyBuilder(source, null!, source);
        var import = Instance(MetadataActorTestData.Method with { UnboundJSImport = new("answer", "Lib.m") });

        var body = builder.Build(import);

        Assert.Equal([CilOperation.Call, CilOperation.Throw], body.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new EntityKey(CoreLib, 0x06000003),
            Assert.IsType<CilOperand.MethodInstance>(body.Instructions[0].Operand).Value.Definition.Key);
        Assert.Throws<ArgumentException>("method", () => builder.Build(Instance(
            MetadataActorTestData.Method with { UnboundJSImport = new("answer", "Lib.m"), RelativeVirtualAddress = 1 })));
    }

    [Fact]
    public void OnlyABodylessMethodThatNeedsAJavaScriptHostGetsAThrowingBody()
    {
        var builder = new HostlessJavaScriptImportBodyBuilder(null!, null!, null!);

        Assert.Throws<ArgumentNullException>("method", () => builder.Build(null!));
        Assert.Throws<ArgumentException>("method", () => builder.Build(Instance(MetadataActorTestData.Method)));
        Assert.Throws<ArgumentException>("method", () => builder.Build(Instance(
            MetadataActorTestData.Method with { RequiresJavaScriptHost = true, RelativeVirtualAddress = 1 })));
    }

    private static MethodInstanceModel Instance(MethodDefinitionModel definition) =>
        new(definition, CliTypeIdentity.FromDefinition(MetadataActorTestData.Type), [], definition.Signature);

    // JSBindingSupport with another method, an Unsupported overload that takes a message, and the parameterless one.
    private sealed class Source : ITypeFinderFactory, ITypeFinder, IMethodRepository
    {
        private static readonly MethodDefinitionModel[] Methods =
        [
            new(new(CoreLib, 0x06000001), SupportKey, "Message", true, MethodSignatureModel.Create(CliValueKind.ManagedReference), 0),
            new(new(CoreLib, 0x06000002), SupportKey, "Unsupported", true,
                MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference), 0),
            new(new(CoreLib, 0x06000003), SupportKey, "Unsupported", true, MethodSignatureModel.Create(CliValueKind.ManagedReference),
                0),
        ];

        internal static TypeDefinitionModel Support { get; } = new(SupportKey,
            "System.Runtime.InteropServices.JavaScript", "JSBindingSupport", false, [],
            [.. Methods.Select(static method => method.Key)]);

        internal int Lookups { get; private set; }

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Assert.Equal("System.Runtime.InteropServices.JavaScript.JSBindingSupport", fullName);
            Lookups++;
            return Support;
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => Methods.Single(method => method.Key == key);
    }
}
