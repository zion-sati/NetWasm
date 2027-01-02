// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class CallEmissionKindResolverTests
{
    [Fact]
    public void ResolvesNativeDeclarationsToTheirDedicatedStrategy()
    {
        var program = new FakeProgram();
        var definition = program.GetMethod(EntryKey) with
        {
            NativeImport = new("mule", "run", System.Reflection.MethodImportAttributes.CallingConventionCDecl,
                false, false, null),
        };
        var request = CreateRequest(definition, CliTypeIdentity.Named(Assembly, "Test", "Native", false));
        var resolver = Assert.IsAssignableFrom<ICallEmissionKindResolver>(
            new CallEmissionKindResolver(program, new FakeIntrinsics(), new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()))));
        Assert.Equal(CallEmissionKind.Native, resolver.Resolve(request, new RecordingInstructionWriter()));
    }
    [Fact]
    public void ResolvesDelegateInvokeBeforeOtherCallKinds()
    {
        var program = new FakeProgram();
        var delegateType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Callback",
            isValueType: false);
        var definition = program.GetMethod(EntryKey) with
        {
            Name = "Invoke",
            IsStatic = false,
        };
        var request = CreateRequest(definition, delegateType);

        Assert.Equal(
            CallEmissionKind.DelegateInvoke,
            new CallEmissionKindResolver(
                new DelegateClassifier(),
                new FakeIntrinsics(),
                new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()))).Resolve(request, GetCodeWriter(request.Instruction)));
    }

    [Fact]
    public void ResolvesPlannedVirtualDispatch()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var declaringType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Type",
            isValueType: false);
        var instance = new MethodInstanceModel(
            method,
            declaringType,
            [],
            method.Signature);
        var caller = instance with
        {
            Definition = method with { Name = "Caller" },
        };
        var instruction = CreateInstructionRequest(CilOperation.CallVirtual);
        instruction = instruction with
        {
            Header = instruction.Header with { MethodInstance = caller },
        };
        var site = new DispatchCallSiteModel(
            caller.CanonicalName,
            instruction.Instruction.Offset,
            instance,
            [new DispatchTargetModel(declaringType, instance)]);
        instruction = instruction with
        {
            Target = instruction.Target with
            {
                DispatchCallSites = Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(
                    site.Key,
                    site)),
            },
        };

        var request = new CallEmissionRequest(instruction, instance, 0, 1);
        var code = new RecordingInstructionWriter();

        Assert.Equal(
            CallEmissionKind.VirtualDispatch,
            new CallEmissionKindResolver(program, new FakeIntrinsics(), new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()))).Resolve(
                request,
                code));
    }

    [Fact]
    public void ResolvesRegisteredIntrinsicBeforeAConservativeDispatchSite()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(StringLengthKey);
        var declaringType = CliTypeIdentity.Named(
            Assembly,
            "System",
            "String",
            isValueType: false);
        var instance = new MethodInstanceModel(
            method,
            declaringType,
            [],
            method.Signature);
        var caller = instance with
        {
            Definition = method with { Name = "Caller" },
        };
        var instruction = CreateInstructionRequest(CilOperation.CallVirtual);
        instruction = instruction with
        {
            Header = instruction.Header with { MethodInstance = caller },
        };
        var site = new DispatchCallSiteModel(
            caller.CanonicalName,
            instruction.Instruction.Offset,
            instance,
            [new DispatchTargetModel(declaringType, instance)]);
        instruction = instruction with
        {
            Target = instruction.Target with
            {
                DispatchCallSites = Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(
                    site.Key,
                    site)),
            },
        };
        var request = new CallEmissionRequest(instruction, instance, 0, 1);

        Assert.Equal(
            CallEmissionKind.RuntimeIntrinsic,
            new CallEmissionKindResolver(program, new FakeIntrinsics(), new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()))).Resolve(
                request,
                new RecordingInstructionWriter()));
    }

    // ValueType's Equals and GetHashCode depend on the receiver's exact type: a call or callvirt
    // site that dispatches on its receiver expands them per receiver; without a site (a
    // constrained call) they expand in place (issue 223's class: a struct's base.Equals).
    [Theory]
    [InlineData(CilOperation.Call, true)]
    [InlineData(CilOperation.CallVirtual, true)]
    [InlineData(CilOperation.Call, false)]
    public void DispatchesAReceiverTypedIntrinsicWhereItsSiteDispatches(CilOperation operation, bool site)
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey) with { Name = "Equals", IsStatic = false };
        var valueType = CliTypeIdentity.Named(Assembly, "System", "ValueType", isValueType: false);
        var instance = new MethodInstanceModel(method, valueType, [], method.Signature);
        var caller = instance with { Definition = method with { Name = "Caller" } };
        var instruction = CreateInstructionRequest(operation);
        instruction = instruction with { Header = instruction.Header with { MethodInstance = caller } };
        if (site)
        {
            var model = new DispatchCallSiteModel(caller.CanonicalName, instruction.Instruction.Offset, instance,
                [new DispatchTargetModel(CliTypeIdentity.Named(Assembly, "Test", "Point", isValueType: true), instance)]);
            instruction = instruction with
            {
                Target = instruction.Target with
                {
                    DispatchCallSites = Lookups.Of(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(model.Key, model)),
                },
            };
        }

        var intrinsics = new ValueTypeEqualsIntrinsics(EntryKey);
        Assert.Equal(site ? CallEmissionKind.VirtualDispatch : CallEmissionKind.RuntimeIntrinsic,
            new CallEmissionKindResolver(program, intrinsics, new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(intrinsics)))
                .Resolve(new CallEmissionRequest(instruction, instance, 0, 2), new RecordingInstructionWriter()));
    }

    private sealed class ValueTypeEqualsIntrinsics(EntityKey method) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey key, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.ValueTypeEquals;
            return key == method;
        }
    }

    [Fact]
    public void ResolvesRuntimeIntrinsicAndImportKinds()
    {
        var program = new FakeProgram();
        var resolver = new CallEmissionKindResolver(program, new FakeIntrinsics(), new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics())));
        var intrinsic = CreateRequest(
            program.GetMethod(StringLengthKey),
            CliTypeIdentity.Named(Assembly, "System", "String", isValueType: false));
        var importedDefinition = program.GetMethod(EntryKey) with
        {
            JSImport = new("run", "tests"),
        };
        var imported = CreateRequest(
            importedDefinition,
            CliTypeIdentity.Named(Assembly, "Test", "Type", isValueType: false));
        var intrinsicCode = new RecordingInstructionWriter();
        var importedCode = new RecordingInstructionWriter();

        Assert.Equal(
            CallEmissionKind.RuntimeIntrinsic,
            resolver.Resolve(intrinsic, intrinsicCode));
        Assert.Equal(
            CallEmissionKind.JavaScriptImport,
            resolver.Resolve(imported, importedCode));
    }

    // The async bindings hold async exports too: a program's call to its own Task-returning export is an ordinary
    // call, and only an import's is an async import call.
    [Fact]
    public void ResolvesAsyncBindingAndFallsBackToDirectCall()
    {
        var program = new FakeProgram();
        var resolver = new CallEmissionKindResolver(program, new FakeIntrinsics(), new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics())));
        CallEmissionRequest Bound(MethodDefinitionModel method)
        {
            var request = CreateRequest(method, CliTypeIdentity.Named(Assembly, "Test", "Type", isValueType: false));
            return request with
            {
                Instruction = request.Instruction with
                {
                    Target = request.Instruction.Target.With(new()
                    {
                        JavaScriptAsyncBindings = ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty.Add(
                            EntryKey,
                            null!),
                    }),
                },
            };
        }
        var asyncRequest = Bound(program.GetMethod(EntryKey) with { JSImport = new("run", "tests") });
        var exportRequest = Bound(program.GetMethod(EntryKey));
        var directRequest = CreateRequest(
            program.GetMethod(ConstructorKey),
            CliTypeIdentity.Named(Assembly, "Test", "Type", isValueType: false));

        Assert.Equal(
            CallEmissionKind.AsyncJSImport,
            resolver.Resolve(asyncRequest, new RecordingInstructionWriter()));
        Assert.Equal(
            CallEmissionKind.Direct,
            resolver.Resolve(exportRequest, new RecordingInstructionWriter()));
        Assert.Equal(
            CallEmissionKind.Direct,
            resolver.Resolve(directRequest, new RecordingInstructionWriter()));
    }

    [Fact]
    public void RejectsNullRequests()
    {
        var resolver = new CallEmissionKindResolver(new FakeProgram(), new FakeIntrinsics(), new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics())));

        Assert.Throws<ArgumentNullException>(() =>
            resolver.Resolve(null!, new RecordingInstructionWriter()));
    }

    private static CallEmissionRequest CreateRequest(
        MethodDefinitionModel definition,
        CliTypeIdentity declaringType)
    {
        var instruction = CreateInstructionRequest(CilOperation.Call);
        var method = new MethodInstanceModel(
            definition,
            declaringType,
            [],
            definition.Signature);
        return new CallEmissionRequest(
            instruction,
            method,
            0,
            definition.Signature.ParameterTypes.Length + (definition.IsStatic ? 0 : 1));
    }

    private sealed class DelegateClassifier : ITypeClassifier
    {
        public bool IsDelegateType(EntityKey type) =>
            type == TypeKey;
    }
}
