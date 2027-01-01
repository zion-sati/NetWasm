// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class DelegateInvokeFinderTests
{
    private static readonly CliTypeIdentity First = CliTypeIdentity.Named(Assembly, "Test", "First", isValueType: false);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(Assembly, "Test", "Second", isValueType: false);

    // A reference names the Invoke by definition, whose type the finder makes, or by instance.
    [Theory]
    [InlineData(CilOperation.Call, true)]
    [InlineData(CilOperation.CallVirtual, true)]
    [InlineData(CilOperation.LoadFunction, true)]
    [InlineData(CilOperation.LoadVirtualFunction, true)]
    [InlineData(CilOperation.NewObject, false)]
    public void EveryReferenceToAnInvokeFindsItsType(CilOperation operation, bool found)
    {
        var program = new Program();
        var second = Program.Invoke(Second, 0x02000031);
        var invokes = Find(program, Request() with
        {
            Methods = ImmutableDictionary<EntityKey, StructuredMethod>.Empty.Add(EntryKey, Body(Definition(1), null,
                I(0, operation, new CilOperand.MethodInstance(second)), I(1, operation, new CilOperand.Entity(Key(0x06000030))))),
            ConstructedMethods = ImmutableDictionary<string, StructuredMethod>.Empty.Add("constructed", Body(Definition(2), null,
                I(0, operation, new CilOperand.MethodInstance(second)))),
        });

        Assert.Equal(found ? [First.CanonicalName, Second.CanonicalName] : [], invokes.Select(static invoke => invoke.DeclaringType.CanonicalName));
        Assert.All(invokes, static invoke => Assert.Equal("Invoke", invoke.Definition.Name));
    }

    // Another method of a delegate type, and an Invoke of a type that is no delegate.
    [Fact]
    public void OnlyADelegatesInvokeCounts()
    {
        var program = new Program();
        var other = Program.Invoke(First, 0x02000030) with { Definition = Definition(0x06000032, "BeginInvoke") with { DeclaringType = Key(0x02000030) } };

        Assert.Empty(Find(program, Request() with
        {
            Methods = ImmutableDictionary<EntityKey, StructuredMethod>.Empty.Add(EntryKey, Body(Definition(1), null,
                I(0, CilOperation.Call, new CilOperand.MethodInstance(other)),
                I(1, CilOperation.Call, new CilOperand.MethodInstance(Program.Invoke(Owner, 0x02000040))))),
        }));
    }

    [Fact]
    public void HostCallbacksAndDynamicInvokesAddTheirs()
    {
        var program = new Program();
        var (first, second) = (Program.Invoke(First, 0x02000030), Program.Invoke(Second, 0x02000031));

        var invokes = Find(program, Request() with
        {
            HostCallbacks = [new(EntryKey, 0, second)],
            MemberExecution = MemberExecutionPlan.Empty with
            {
                DelegateInvocation = new(ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("first", first), [], second, second, second, second),
            },
        });

        Assert.Equal([first, second], invokes);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var program = new Program();

        Assert.Throws<ArgumentNullException>("request", () => Find(program, null!));
        Assert.Throws<ArgumentNullException>("invoked", () => new DelegateInvokeFinder(null!));
        Assert.Throws<ArgumentNullException>("types", () => new InvokedDelegateReader(null!, program, program));
        Assert.Throws<ArgumentNullException>("methods", () => new InvokedDelegateReader(program, null!, program));
        Assert.Throws<ArgumentNullException>("typeClassifier", () => new InvokedDelegateReader(program, program, null!));
        Assert.Throws<ArgumentNullException>("instructions", () => new InvokedDelegateReader(program, program, program).Read(null!));
    }

    private static ImmutableArray<MethodInstanceModel> Find(Program program, WasmEmissionRequest request) =>
        new DelegateInvokeFinder(new InvokedDelegateReaderFactory().Create(program, program, program)).Find(request);

    // Types 0x02000030 and 0x02000031 are delegates, and method 0x06000030 is the first's Invoke.
    private sealed class Program : ITypeRepository, IMethodRepository, ITypeClassifier
    {
        public static MethodInstanceModel Invoke(CliTypeIdentity type, int declaringType)
        {
            var definition = Definition(0x06000030, "Invoke") with { DeclaringType = Key(declaringType) };
            return new(definition, type, [], definition.Signature);
        }

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            Assert.Equal(Key(0x06000030), key);
            return Definition(0x06000030, "Invoke") with { DeclaringType = Key(0x02000030) };
        }

        public TypeDefinitionModel GetTypeDefinition(EntityKey key)
        {
            Assert.Equal(Key(0x02000030), key);
            return new(key, "Test", "First", false, [], []);
        }

        public bool IsDelegateType(EntityKey type) => type.MetadataToken is 0x02000030 or 0x02000031;
    }
}
