// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Metadata.Inputs;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A method's contribution covers what each comparison with typeof in it holds back, which the program gains once the
// type's Type object can exist: an edit that changes it changes the contribution.
public sealed class MethodContributionFingerprintGroupTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    [Fact]
    public void EachGroupsTypePlaceAndFactsCount()
    {
        InputFingerprint[] fingerprints =
        [
            Of(),
            Of(Group(X)),
            Of(Group(Y)),
            Of(Group(X), Group(Y)),
            Of(Group(X), Group(Y, parent: 0)),
            Of(Group(X) with { Instructions = Facts() with { RuntimeTypes = [Y] } }),
            Of(Group(X) with { Instructions = Facts() with { ConstructedTypes = [Y] } }),
            Of(Group(X) with { Instructions = Facts() with { AllocatedTypes = [Y] } }),
            Of(Group(X) with { Instructions = Facts() with { Strings = ["y"] } }),
            Of(Group(X) with { RequiredTypes = [Y] }),
            .. EachFact().Select(group => Of(group)),
        ];

        Assert.Equal(fingerprints.Length, fingerprints.Distinct().Count());
        Assert.Equal(Of(Group(X), Group(Y)), Of(Group(X), Group(Y)));
    }

    // A finally (or fault) region guarded by a comparison holds no type back.
    [Fact]
    public void AGroupsRegionWithoutACatchTypeHoldsNothingBack()
    {
        Assert.Equal(Of(Group(X)),
            Of(Group(X) with { Regions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] }));
    }

    // One group of X per kind of fact it holds back, and per flag, each with one fact of that kind.
    private static IEnumerable<TypeSwitchGroup> EachFact()
    {
        var method = Method("Fixture.Target", "Run", 5);
        var field = new FieldInstanceModel(
            new(new(Assembly, 0x04000001), new(Assembly, 0x02000005), "Value", CliValueKind.I4, true), Y, Y);
        var site = new ManagedCallSite(new(new("Caller"), 4), ManagedCallOperation.Virtual, new(method.CanonicalName),
            method, Y);
        var type = new EntityKey(Assembly, 0x02000009);
        var facts = Facts();
        ReachabilityInstructionAnalysis[] each =
        [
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
        ];
        foreach (var instructions in each) yield return Group(X) with { Instructions = instructions };
        yield return Group(X) with { Exceptions = [new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException")] };
        yield return Group(X) with { Regions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, type, null)] };
    }

    private static InputFingerprint Of(params TypeSwitchGroup[] groups) =>
        MethodContributionFingerprint.Of(MethodAnalysis(groups));
}
