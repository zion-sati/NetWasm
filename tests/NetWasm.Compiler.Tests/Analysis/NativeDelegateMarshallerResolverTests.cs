// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class NativeDelegateMarshallerResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Delegates");
    private static readonly CliTypeIdentity Callback = CliTypeIdentity.Named(Assembly, "", "Callback", isValueType: false);

    [Fact]
    public void ADelegateTypeNativeCodeCanCallHasAMarshallerOfItsOwn()
    {
        var program = new Program(isCallable: true);

        var marshaller = new NativeDelegateMarshallerResolver(program, program, program).Resolve(Callback);

        Assert.Equal(CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(Program.Marshaller), [Callback]), marshaller);
        Assert.Equal(["System.Runtime.InteropServices.NativeDelegateMarshaller`1"], program.Asked);
    }

    // An event handler's type, or Delegate itself.
    [Fact]
    public void AnyOtherHasNoneAndNeedsNoTypeOfTheCoreLibrary()
    {
        var program = new Program(isCallable: false);

        Assert.Null(new NativeDelegateMarshallerResolver(program, program, program).Resolve(Callback));
        Assert.Empty(program.Asked);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Program(isCallable: true);

        Assert.Throws<ArgumentNullException>("types", () => new NativeDelegateMarshallerResolver(null!, program, program));
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new NativeDelegateMarshallerResolver(program, null!, program));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeDelegateMarshallerResolver(program, program, null!));
        Assert.Throws<ArgumentNullException>("delegateType", () => new NativeDelegateMarshallerResolver(program, program, program).Resolve(null!));
    }

    // A delegate type with a constructor and an Invoke, which has a native callback or not.
    private sealed class Program(bool isCallable) : ITypeFinder, ITypeDefinitionResolver, IMethodRepository
    {
        private static readonly EntityKey Constructor = new(Assembly, 0x06000001);
        private static readonly EntityKey Invoke = new(Assembly, 0x06000002);

        internal static readonly TypeDefinitionModel Marshaller = new(new(new("CoreLib"), 0x02000009), "System.Runtime.InteropServices",
            "NativeDelegateMarshaller`1", false, [], [])
        { GenericArity = 1 };

        internal List<string> Asked { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string consumer)
        {
            Asked.Add(fullName);
            return Marshaller;
        }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Assembly, 0x02000001), "", "Callback", false, [], [Constructor, Invoke]);

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, new(Assembly, 0x02000001), key == Invoke ? "Invoke" : ".ctor", false, new(CliValueKind.Void, []), 0)
            {
                NativeDelegateCallback = key == Invoke && isCallable ? new EntityKey(Assembly, 0x06000003) : null,
            };
    }
}
