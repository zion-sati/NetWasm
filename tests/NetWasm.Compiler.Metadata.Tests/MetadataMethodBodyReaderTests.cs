// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataMethodBodyReaderTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void PhysicalBodiesAndOrdinaryExternsUseTheDecoderWithoutCreatingAnAccessorResolver(
        bool physical, bool annotated, bool instance)
    {
        using var fixture = new Fixture(physical, annotated);
        var reader = fixture.CreateReader();

        var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);

        // A definition decodes for its instance, as runtime-provided bodies are built.
        Assert.Same(fixture.Body, result);
        Assert.Equal(instance ? 1 : 2, fixture.AssemblyReads);
        Assert.Equal(1, fixture.DecoderCreations);
        Assert.Equal(1, fixture.InstanceDecodes);
        Assert.Equal(instance ? 0 : 1, fixture.MethodResolutions);
        Assert.Equal(1, fixture.IntrinsicBuilds);
        Assert.Equal(0, fixture.AccessorCreations);
        Assert.Equal(0, fixture.Bindings);
        Assert.Equal(0, fixture.BodyBuilds);
        Assert.Equal(0, fixture.DelegateCallBuilds);
    }

    // A runtime-async method (runtime-async=on) runs its decoded body as the runtime async lowering rewrites it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RuntimeAsyncMethodsRunTheirLoweredBody(bool instance)
    {
        using var fixture = new Fixture(physical: true, annotated: false, runtimeAsync: true);
        var reader = fixture.CreateReader();

        var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);

        Assert.Same(fixture.LoweredBody, result);
        Assert.Equal((1, 1, 0), (fixture.InstanceDecodes, fixture.RuntimeAsyncBuilds, fixture.IntrinsicBuilds));
    }

    // A runtime-async method's separate body, read by its definition, is its method's lowered body: the definition reads
    // as the body over its method's instance (RuntimeAsyncBodies.Over), whose source is the method's.
    [Fact]
    public void ASeparateRuntimeAsyncBodyReadByItsDefinitionRunsItsMethodsLoweredBody()
    {
        using var fixture = new Fixture(physical: true, annotated: false, runtimeAsync: true) { SeparateBody = true };
        var method = fixture.Method.Definition;
        var body = new MethodDefinitionModel(new(method.Key.Assembly, RuntimeAsyncBodies.Token(method.Key.MetadataToken)),
            method.DeclaringType, method.Name, method.IsStatic, RuntimeAsyncBodies.Signature(method.Signature), 0)
        {
            RuntimeAsyncBodyOf = method.Key,
        };

        Assert.Same(fixture.LoweredBody, fixture.CreateReader().ReadMethodBody(body));
        Assert.Equal((1, 1), (fixture.InstanceDecodes, fixture.RuntimeAsyncBuilds));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BodylessDelegateAsynchronousCallsUseTheRuntimeProvidedBody(bool instance)
    {
        using var fixture = new Fixture(physical: false, annotated: false, delegateCall: true);

        var reader = fixture.CreateReader();
        var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);

        Assert.Same(fixture.Body, result);
        Assert.Equal(1, fixture.DelegateCallBuilds);
        Assert.Equal(instance ? 0 : 1, fixture.MethodResolutions);
        Assert.Equal(0, fixture.DecoderCreations);
        Assert.Equal(0, fixture.AccessorCreations);
        Assert.Equal(0, fixture.BodyBuilds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BodylessAccessorsBindTheirClosedInstanceAndReuseTheLazyResolver(bool instance)
    {
        using var fixture = new Fixture(physical: false, annotated: true);
        var reader = fixture.CreateReader();
        for (var read = 0; read < 2; read++)
        {
            var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);
            Assert.Same(fixture.Body, result);
        }

        Assert.Equal(instance ? 0 : 2, fixture.AssemblyReads);
        Assert.Equal(instance ? 0 : 2, fixture.MethodResolutions);
        Assert.Equal(1, fixture.AccessorCreations);
        Assert.Equal(2, fixture.Bindings);
        Assert.Equal(2, fixture.BodyBuilds);
        Assert.Equal(0, fixture.DecoderCreations);
        Assert.Equal(0, fixture.InstanceDecodes);
    }

    [Fact]
    public void ADelegateOverANativeFunctionUsesTheCompilerProvidedBodyWithoutDecoding()
    {
        using var fixture = new Fixture(physical: true, annotated: false) { NativeDelegateBody = true };

        Assert.Same(fixture.Body, fixture.CreateReader().ReadMethodBody(fixture.Method));
        Assert.Equal((1, 0), (fixture.IntrinsicBuilds, fixture.InstanceDecodes));
    }

    [Fact]
    public void TheCallOfTheUpdateHandlersUsesTheCompilerProvidedBodyWithoutDecoding()
    {
        using var fixture = new Fixture(physical: false, annotated: false) { MetadataUpdateNotification = true };

        Assert.Same(fixture.Body, fixture.CreateReader().ReadMethodBody(fixture.Method));
        Assert.Equal(0, fixture.InstanceDecodes);
    }

    [Fact]
    public void ADelegateTypesCallbackUsesTheCompilerProvidedBodyWithoutDecoding()
    {
        using var fixture = new Fixture(physical: false, annotated: false, delegateCallback: true);

        Assert.Same(fixture.Body, fixture.CreateReader().ReadMethodBody(fixture.Method));
        Assert.Equal((1, 0), (fixture.DelegateCallbackBuilds, fixture.InstanceDecodes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsafeIntrinsicsUseTheCompilerProvidedBodyWithoutDecoding(bool instance)
    {
        using var fixture = new Fixture(physical: true, annotated: false) { IntrinsicBody = true };

        var reader = fixture.CreateReader();
        var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);

        Assert.Same(fixture.Body, result);
        Assert.Equal(1, fixture.IntrinsicBuilds);
        Assert.Equal(instance ? 0 : 1, fixture.MethodResolutions);
        Assert.Equal(0, fixture.DecoderCreations);
        Assert.Equal(0, fixture.InstanceDecodes);
    }

    // An edit may add or remove the member that the accessor looks for.
    [Fact]
    public void AnAccessorsBodyKnowsWhatItLookedFor()
    {
        using var probe = new Fixture(physical: false, annotated: true);
        var asked = new AskedMember(MemberLookupKind.Method, "Old");
        using var fixture = new Fixture(physical: false, annotated: true) { AccessorBinding = new UnsafeAccessorBinding.Method(probe.Method) { Asked = asked } };

        Assert.Equal([asked], fixture.CreateReader().ReadMethodBody(fixture.Method).AskedMembers);
    }

    // An accessor whose shape .NET leaves undefined keeps its throwing body, marked with the accessor and why, for
    // NW1025; any other failure's body is the builder's own.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AccessorsWithAnUndefinedShapeAreMarkedForTheirWarning(bool undefined)
    {
        using var probe = new Fixture(physical: false, annotated: true);
        using var fixture = new Fixture(physical: false, annotated: true)
        {
            AccessorBinding = new UnsafeAccessorBinding.Failure(probe.Method)
            {
                Undefined = undefined ? "its receiver is undefined" : null,
            },
        };

        var body = fixture.CreateReader().ReadMethodBody(fixture.Method);

        if (undefined)
        {
            Assert.Equal(fixture.Body with { UndefinedAccessor = new("formatted accessor", "its receiver is undefined") },
                body);
        }
        else
        {
            Assert.Same(fixture.Body, body);
        }
    }

    [Fact]
    public void BindingFailurePropagatesWithoutDecodingOrBuildingABody()
    {
        using var fixture = new Fixture(physical: false, annotated: true);
        fixture.BindingError = new InvalidOperationException("unsupported accessor shape");

        Assert.Same(fixture.BindingError, Assert.Throws<InvalidOperationException>(() =>
            fixture.CreateReader().ReadMethodBody(fixture.Method)));
        Assert.Equal(1, fixture.Bindings);
        Assert.Equal(0, fixture.BodyBuilds);
        Assert.Equal(0, fixture.DecoderCreations);
    }

    // A P/Invoke that takes runtime marshalling has no physical body; its stub builder makes one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BodylessMarshallingStubsUseTheStubBody(bool instance)
    {
        using var fixture = new Fixture(physical: false, annotated: false, marshallingStub: true);

        var reader = fixture.CreateReader();
        var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);

        Assert.Same(fixture.Body, result);
        Assert.Equal(1, fixture.MarshallingStubBuilds);
        Assert.Equal(0, fixture.UnboundNativeImportBuilds);
        Assert.Equal(0, fixture.HostlessJavaScriptImportBuilds);
        Assert.Equal(0, fixture.DecoderCreations);
        Assert.Equal(0, fixture.DelegateCallBuilds);
    }

    // NetWasm's own JSImport where no JavaScript host runs the program has no physical body and is no import; the
    // host-less import builder makes its throwing body.
    [Fact]
    public void BodylessJavaScriptImportsWithoutAHostUseTheThrowingBody()
    {
        using var fixture = new Fixture(physical: false, annotated: false, hostlessJavaScriptImport: true);

        var result = fixture.CreateReader().ReadMethodBody(fixture.Method);

        Assert.Same(fixture.Body, result);
        Assert.Equal(1, fixture.HostlessJavaScriptImportBuilds);
        Assert.Equal(0, fixture.UnboundNativeImportBuilds);
        Assert.Equal(0, fixture.DecoderCreations);
    }

    // A [JSImport] of NetWasm's own that no JavaScript host binds carries its declaration as an unbound import; the
    // host-less import builder makes its throwing body too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BodylessUnboundJavaScriptImportsUseTheThrowingBody(bool instance)
    {
        using var fixture = new Fixture(physical: false, annotated: false, unboundJSImport: true);

        var reader = fixture.CreateReader();
        var result = instance ? reader.ReadMethodBody(fixture.Method) : reader.ReadMethodBody(fixture.Method.Definition);

        Assert.Same(fixture.Body, result);
        Assert.Equal(1, fixture.HostlessJavaScriptImportBuilds);
        Assert.Equal(0, fixture.UnboundNativeImportBuilds);
        Assert.Equal(0, fixture.MarshallingStubBuilds);
        Assert.Equal(0, fixture.DecoderCreations);
    }

    // A body naming a member its declaring type lacks becomes the missing-member body; any other failure to decode,
    // an ambiguous reference among them, still fails the compile.
    [Fact]
    public void AMissingMemberDecodesToTheMissingMemberBodyAndOtherFailuresPropagate()
    {
        using var fixture = new Fixture(physical: true, annotated: false);
        var missing = new MissingMemberReference(MissingMemberKind.Field, "System.Int32 Owner.Gone", "formatted accessor", 4,
            "missing");
        fixture.DecodeError = new CompilerException(new(DiagnosticCode.MissingApi, "missing", "formatted accessor", 4)
        {
            MissingMember = missing,
        });

        Assert.Same(fixture.Body, fixture.CreateReader().ReadMethodBody(fixture.Method));
        Assert.Same(missing, fixture.BuiltMissingMember);

        var ambiguous = new CompilerException(new(DiagnosticCode.AssemblyResolution, "ambiguous"));
        fixture.DecodeError = ambiguous;
        Assert.Same(ambiguous, Assert.Throws<CompilerException>(() => fixture.CreateReader().ReadMethodBody(fixture.Method)));
        var unexplained = new CompilerException(new(DiagnosticCode.MissingApi, "missing without its member"));
        fixture.DecodeError = unexplained;
        Assert.Same(unexplained, Assert.Throws<CompilerException>(() => fixture.CreateReader().ReadMethodBody(fixture.Method)));
    }

    // A type its assembly lacks, met while decoding (a member reference's type) or named by a type token after it,
    // makes the body the missing-member body too, placed in the method decoding it.
    [Fact]
    public void AMissingTypeDecodesToTheMissingMemberBodyWhereverItSurfaces()
    {
        using var fixture = new Fixture(physical: true, annotated: false);
        var type = new MissingMemberReference(MissingMemberKind.Type, "Gone.Type", "", 0, "not found") { Assembly = "Gone" };
        fixture.DecodeError = new CompilerException(new(DiagnosticCode.AssemblyResolution, "not found", "formatted accessor", 6)
        {
            MissingMember = type,
        });

        Assert.Same(fixture.Body, fixture.CreateReader().ReadMethodBody(fixture.Method));
        Assert.Equal(type with { Method = "formatted accessor", IlOffset = 6 }, fixture.BuiltMissingMember);
        Assert.Equal("Could not load type 'Gone.Type' from assembly 'Gone'.", fixture.BuiltMissingMember!.ExceptionMessage);
        Assert.Equal("System.TypeLoadException", fixture.BuiltMissingMember.ExceptionType);

        fixture.DecodeError = null;
        fixture.MissingType = type with { Method = "formatted", IlOffset = 2 };
        Assert.Same(fixture.Body, fixture.CreateReader().ReadMethodBody(fixture.Method));
        Assert.Same(fixture.MissingType, fixture.BuiltMissingMember);
    }

    private sealed class Fixture : IDisposable, ICilDecoderFactory, ICilDecoder,
        IManagedAssemblyResolver, IMetadataMethodReferenceResolver, ISymbolFormatter,
        IUnsafeAccessorTargetResolverFactory, IUnsafeAccessorTargetResolver, IUnsafeAccessorBodyBuilder,
        IDelegateAsynchronousCallBodyBuilder, IUnsafeIntrinsicBodyBuilder, INativeDelegateBodyBuilder, INativeDelegateCallbackBodyBuilder,
        IUnboundNativeImportBodyBuilder,
        IHostlessJavaScriptImportBodyBuilder, IMetadataUpdateNotificationBodyBuilder,
        INativeMarshallingStubBodyBuilder, IMissingMemberBodyBuilder, IMissingTypeFinder, IRuntimeAsyncBodyBuilder,
        IRuntimeAsyncResumerBodyBuilder, IRuntimeAsyncSourceReader, IRuntimeAsyncEntryBuilder, IMethodRepository,
        IRuntimeAsyncBodyPlacement
    {
        private readonly ManagedAssembly _assembly;
        internal UnsafeAccessorBinding AccessorBinding { get; init; }
        internal MethodInstanceModel Method { get; }
        internal CilMethodBody Body { get; }
        internal int AssemblyReads, DecoderCreations, InstanceDecodes,
            MethodResolutions, AccessorCreations, Bindings, BodyBuilds, DelegateCallBuilds, IntrinsicBuilds, UnboundNativeImportBuilds,
            MarshallingStubBuilds, RuntimeAsyncBuilds, HostlessJavaScriptImportBuilds, DelegateCallbackBuilds;
        internal CilMethodBody LoweredBody { get; } = null!;
        internal Exception? BindingError { get; set; }
        internal Exception? DecodeError { get; set; }
        internal MissingMemberReference? BuiltMissingMember { get; private set; }
        internal MissingMemberReference? MissingType { get; set; }
        // Whether the method is an Unsafe intrinsic, whose body the compiler builds.
        internal bool IntrinsicBody { get; init; }
        internal bool NativeDelegateBody { get; init; }
        internal bool MetadataUpdateNotification { get; init; }
        // Whether a runtime-async method's separate body is read: the method is found by its key, and the body's instance
        // and its source's are made afresh, so they are compared by key.
        internal bool SeparateBody { get; init; }

        internal Fixture(bool physical, bool annotated, bool delegateCall = false, bool marshallingStub = false,
            bool runtimeAsync = false, bool hostlessJavaScriptImport = false, bool unboundJSImport = false, bool delegateCallback = false)
        {
            var imageBuilder = new PersistedAssemblyBuilder(new AssemblyName("Accessors"), typeof(object).Assembly);
            _ = imageBuilder.DefineDynamicModule("Accessors").DefineType("Owner").CreateType();
            using var image = new MemoryStream();
            imageBuilder.Save(image);
            _assembly = ManagedAssemblyTestFactory.Parse("memory/accessors.dll", image.ToArray(),
                AssemblyIdentityAliases.Empty, new ValueTypeDefinitionStackKindResolver(), NativeImportReaders.Create());
            var signature = new MethodSignatureModel(CliValueKind.Void, []);
            var definition = new MethodDefinitionModel(new(_assembly.Identity, 0x06000001),
                new(_assembly.Identity, 0x02000002), "Accessor", true, signature, physical ? 1 : 0)
            {
                UnsafeAccessor = annotated ? new UnsafeAccessorDeclaration(1, "Target", true, false) : null,
                IsDelegateAsynchronousCall = delegateCall,
                IsRuntimeAsync = runtimeAsync,
                RequiresJavaScriptHost = hostlessJavaScriptImport,
                NativeMarshallingStub = marshallingStub
                    ? new(new(_assembly.Identity, unchecked((int)0x86000001)))
                    : null,
                NativeDelegateCallbackOf = delegateCallback ? new EntityKey(_assembly.Identity, 0x06000002) : null,
                UnboundJSImport = unboundJSImport ? new InteropImportDeclaration("answer", "Lib.m") : null,
            };
            Method = new(definition, CliTypeIdentity.Named(_assembly.Identity, "", "Owner", false), [], signature);
            Body = new(definition, 1, [], []) { MethodInstance = Method };
            LoweredBody = new(definition, 2, [], []) { MethodInstance = Method };
            AccessorBinding = new UnsafeAccessorBinding.Method(Method);
        }

        internal IMethodBodyReader CreateReader() => Assert.IsAssignableFrom<IMethodBodyReader>(
            new MetadataMethodBodyReader(this, this, this, this, this, this, new AccessorTypeNameReader(), this, this, this, this, this, this, this, this, this, this, this,
                this, this, this, this, new RuntimeAsyncOwnerResolver(this),
                new NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports.NativeImportForwarderBodyBuilder(this),
                new NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports.NativeImportAddressRedirector(this), this));
        public void Dispose() => _assembly.Dispose();

        ICilDecoder ICilDecoderFactory.Create() { DecoderCreations++; return this; }
        public CilMethodBody Decode(ManagedAssembly source, MethodInstanceModel method)
        {
            Assert.Same(_assembly, source);
            if (SeparateBody) Assert.Equal(Method.Definition.Key, method.Definition.Key);
            else Assert.Same(Method, method);
            InstanceDecodes++;
            if (DecodeError is not null) throw DecodeError;
            return Body;
        }
        public ManagedAssembly Resolve(AssemblyIdentity identity)
        {
            Assert.Equal(_assembly.Identity, identity);
            AssemblyReads++;
            return _assembly;
        }
        public MethodInstanceModel Resolve(MetadataAssemblySnapshot source, int metadataToken,
            string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            Assert.Same(_assembly.Metadata, source);
            Assert.Equal(Method.Definition.Key.MetadataToken, metadataToken);
            Assert.Equal("formatted accessor", methodDisplayName);
            Assert.Equal(0, ilOffset);
            Assert.Null(genericContext);
            MethodResolutions++;
            return Method;
        }
        public string Format(MethodDefinitionModel method)
        {
            Assert.Same(Method.Definition, method);
            return "formatted accessor";
        }
        public string Format(EntityKey key) => throw new NotSupportedException();
        IUnsafeAccessorTargetResolver IUnsafeAccessorTargetResolverFactory.Create() { AccessorCreations++; return this; }
        public UnsafeAccessorBinding Resolve(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            Bindings++;
            if (BindingError is not null) throw BindingError;
            return AccessorBinding;
        }
        public CilMethodBody Build(MethodInstanceModel method, UnsafeAccessorBinding binding)
        {
            Assert.Same(Method, method);
            Assert.Same(AccessorBinding, binding);
            BodyBuilds++;
            return Body;
        }
        public CilMethodBody Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            DelegateCallBuilds++;
            return Body;
        }
        CilMethodBody IRuntimeAsyncResumerBodyBuilder.Build(MethodInstanceModel resumer) =>
            throw new InvalidOperationException("no resumption stub in these methods");
        CilMethodBody IRuntimeAsyncEntryBuilder.Build(MethodInstanceModel method) =>
            throw new InvalidOperationException("no runtime-async entry in these methods");
        MethodDefinitionModel IMethodRepository.GetMethod(EntityKey key) => SeparateBody && key == Method.Definition.Key
            ? Method.Definition
            : throw new InvalidOperationException("no method lookup in these methods");
        bool IRuntimeAsyncBodyPlacement.Separates(MethodDefinitionModel method) => false;
        CilMethodBody IRuntimeAsyncSourceReader.Read(MethodInstanceModel method) => Decode(_assembly, method);
        CilMethodBody IRuntimeAsyncBodyBuilder.Build(MethodInstanceModel method, CilMethodBody body)
        {
            if (SeparateBody) Assert.Equal(Method.Definition.Key, method.Definition.RuntimeAsyncBodyOf);
            else Assert.Same(Method, method);
            Assert.Same(Body, body);
            RuntimeAsyncBuilds++;
            return LoweredBody;
        }
        CilMethodBody? IUnsafeIntrinsicBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            IntrinsicBuilds++;
            return IntrinsicBody ? Body : null;
        }
        CilMethodBody INativeDelegateCallbackBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            DelegateCallbackBuilds++;
            return Body;
        }
        CilMethodBody? INativeDelegateBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            return NativeDelegateBody ? Body : null;
        }
        CilMethodBody? IMetadataUpdateNotificationBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            return MetadataUpdateNotification ? Body : null;
        }
        CilMethodBody IUnboundNativeImportBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            UnboundNativeImportBuilds++;
            return Body;
        }
        CilMethodBody IHostlessJavaScriptImportBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            HostlessJavaScriptImportBuilds++;
            return Body;
        }
        CilMethodBody INativeMarshallingStubBodyBuilder.Build(MethodInstanceModel method)
        {
            Assert.Same(Method, method);
            MarshallingStubBuilds++;
            return Body;
        }
        CilMethodBody IMissingMemberBodyBuilder.Build(MethodInstanceModel method, MissingMemberReference missing)
        {
            Assert.Same(Method, method);
            BuiltMissingMember = missing;
            return Body;
        }
        MissingMemberReference? IMissingTypeFinder.Find(CilMethodBody body, string method) => MissingType;
    }
}
