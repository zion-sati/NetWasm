// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A group's facts are named with their kind, so the same type held back as two kinds of fact is two names.
public sealed class TypeSwitchGroupFactNamerTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    private readonly TypeSwitchGroupFactNamer _namer = new();

    [Fact]
    public void EachKindOfFactHasItsOwnName()
    {
        TypeSwitchGroup[] groups =
        [
            Group(X),
            .. EachFact().Select(static facts => Group(X) with { Instructions = facts }),
            Group(X) with { RequiredTypes = [Y] },
            Group(X) with { Exceptions = [new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException")] },
            Group(X) with { Regions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, new EntityKey(Assembly, 0x02000009), null)] },
        ];

        var names = groups.Select(group => string.Join('|', _namer.Name(group))).ToArray();

        Assert.Equal(names.Length, names.Distinct().Count());
        Assert.Equal(["flags:0"], _namer.Name(Group(X)));
    }

    // A finally (or fault) region guarded by a comparison holds no type back.
    [Fact]
    public void ARegionWithoutACatchTypeHasNoName() => Assert.Equal(_namer.Name(Group(X)),
        _namer.Name(Group(X) with { Regions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] }));

    // An instruction analysis per kind of fact, and per flag, each with one fact of that kind.
    internal static ReachabilityInstructionAnalysis[] EachFact()
    {
        var method = Method("Fixture.Target", "Run", 5);
        var field = new FieldInstanceModel(
            new(new(Assembly, 0x04000001), new(Assembly, 0x02000005), "Value", CliValueKind.I4, true), Y, Y);
        var site = new ManagedCallSite(new(new("Caller"), 4), ManagedCallOperation.Virtual, new(method.CanonicalName),
            method, Y);
        var type = new EntityKey(Assembly, 0x02000009);
        var facts = Facts();
        return
        [
            facts with { RuntimeTypes = [Y] },
            facts with { TypeObjects = [Y] },
            facts with { ConstructedTypes = [Y] },
            facts with { AllocatedTypes = [Y] },
            facts with { Strings = ["y"] },
            facts with { Types = [type] },
            facts with { Methods = [new(CilOperation.Call, method)] },
            facts with { Entities = [new(CilOperation.LoadTypeToken, type)] },
            facts with { Fields = [field] },
            facts with { Dispatches = [new("Caller@4", new("Caller", 4, method, CilOperation.CallVirtual, Y))] },
            facts with { CallableMethods = [method] },
            facts with { MethodDescriptors = [method] },
            facts with { FieldDescriptors = [field] },
            facts with { NativeCallbacks = [method] },
            facts with { CallSites = [site] },
            facts with { RequiresTypeFacts = true },
            facts with { RequiresGenericArguments = true },
            facts with { RequiresMemberNames = true },
            facts with { RequiresDeclaringTypes = true },
            facts with { RequiresGenericDefinitions = true },
            facts with { RequiresAssemblies = true },
            facts with { RequiresElementTypes = true },
            facts with { RequiresTypeAttributes = true },
            facts with { RequiresInterfaces = true },
            facts with { RequiresManifestResources = true },
            facts with { RequiresAssemblyNames = true },
            facts with { RequiresAssemblyEnumeration = true },
            facts with { RequiresNullableUnderlyingTypes = true },
            facts with { LookedUpDefinitions = [Y] },
            facts with { LooksUpUnknownDefinition = true },
        ];
    }
}
