// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class ReachabilityInstructionApplierTests
{
    private static readonly ReachabilityInstructionAnalysis Nothing = new([], [], [], [], [], [], [], [], [], [], []);

    private readonly ExpansionSession _closure = new();

    // Each need the instructions have is the program's from then on.
    [Fact]
    public void EachRequirementIsTheProgramsOwn()
    {
        var requirements = typeof(ReachabilityInstructionAnalysis).GetProperties()
            .Where(property => property.Name.StartsWith("Requires", StringComparison.Ordinal)).ToArray();
        Assert.Equal(13, requirements.Length);
        foreach (var requirement in requirements)
        {
            var closure = new ExpansionSession();
            var analysis = Nothing with { };
            requirement.SetValue(analysis, true);

            new ReachabilityInstructionApplier(closure.World).Apply(closure.Session, analysis);
            new ReachabilityInstructionApplier(closure.World).Apply(closure.Session, Nothing);

            Assert.Equal([requirement.Name], typeof(ReachabilityLedger)
                .GetProperties(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(property => property.PropertyType == typeof(bool) && (bool)property.GetValue(closure.Ledger)!)
                .Select(property => property.Name));
        }
    }

    [Fact]
    public void AddsTheTypesTheInstructionsName()
    {
        var (handleKey, handle) = _closure.World.Define("Test.Handle");
        var (boxKey, box) = _closure.World.Define("Test.Box");
        var (plainKey, plain) = _closure.World.Define("Test.Plain");
        var pointer = CliTypeIdentity.UnmanagedPointer(box);
        _closure.Session.CurrentDependencyPath = [Step];

        Apply(Nothing with { RuntimeTypes = [handle], ConstructedTypes = [pointer], AllocatedTypes = [box], Types = [plainKey], Strings = ["text"] });

        var ledger = _closure.Ledger;
        Assert.Equal([handle], _closure.Session.TypeHandleSeeds);
        Assert.Equal([handle], ledger.RuntimeTypes);
        Assert.Equal([pointer], ledger.ConstructedTypes);
        Assert.Equal([box], ledger.AllocatedTypes);
        Assert.Equal([handleKey, plainKey], ledger.Types);
        Assert.Equal([Step], ledger.TypeDependencyPaths[plain.CanonicalName]);
        Assert.Equal(["text"], ledger.Strings);
        Assert.DoesNotContain(boxKey, ledger.Types);
    }

    // A type the instructions only name is a run-time type whose Type object nothing makes yet: a comparison with it stays
    // closed until other instructions can make it.
    [Fact]
    public void OnlyATypeWhoseTypeObjectTheInstructionsMakeIsSeen()
    {
        var (_, tested) = _closure.World.Define("Test.Tested");
        var (_, made) = _closure.World.Define("Test.Made");

        Apply(Nothing with { RuntimeTypes = [tested, made], TypeObjects = [made] });

        var ledger = _closure.Ledger;
        Assert.Equal([tested, made], ledger.RuntimeTypes);
        Assert.Equal([made], ledger.TypeObjects);
        Assert.True(ledger.TypeSwitches.CanMake(made));
        Assert.False(ledger.TypeSwitches.CanMake(tested));

        Apply(Nothing with { RuntimeTypes = [tested], TypeObjects = [tested] });

        Assert.True(ledger.TypeSwitches.CanMake(tested));
    }

    [Fact]
    public void AddsTheMembersTheInstructionsUse()
    {
        var (owner, ownerType) = _closure.World.Define("Test.Owner", 0, "Run", "Described", "Address", "Callback");
        var (element, _) = _closure.World.Define("Test.Element");
        foreach (var type in new[]
        {
            "System.Array", "System.Void", "System.Int32", MemberDescriptorTypes.Method, MemberDescriptorTypes.Field,
        }) _closure.World.Define(type);
        var methods = _closure.World.GetTypeDefinition(owner).Methods
            .Select(key => _closure.World.ResolveMethodInstance(key.Assembly, key.MetadataToken, "", 0)).ToArray();
        var field = Field("Value", owner, ownerType, 1);
        var described = Field("Described", owner, ownerType, 2);
        var dispatch = new DispatchDeclaration("Caller", 3, methods[0], CilOperation.CallVirtual);

        Apply(Nothing with
        {
            Methods = [new(CilOperation.Call, methods[0])],
            Entities = [new(CilOperation.NewArray, element)],
            Fields = [field],
            MethodDescriptors = [methods[1]],
            FieldDescriptors = [described],
            Dispatches = [new("Caller@3", dispatch)],
            CallableMethods = [methods[2]],
            NativeCallbacks = [methods[3]],
        });

        var ledger = _closure.Ledger;
        Assert.Contains(methods[0].CanonicalName, ledger.Discovered);
        Assert.Contains(element, ledger.Types);
        Assert.Equal([field.Definition.Key], ledger.Fields);
        Assert.Equal([methods[1].CanonicalName], ledger.MethodDescriptors.Keys);
        Assert.Equal([described.CanonicalName], ledger.FieldDescriptors.Keys);
        Assert.Same(dispatch, Assert.Single(ledger.DispatchDeclarations).Value);
        Assert.Equal([methods[2].CanonicalName], ledger.CallableMethods.Keys);
        Assert.Equal([methods[3].CanonicalName], ledger.NativeCallbacks.Keys);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var applier = new ReachabilityInstructionApplier(_closure.World);
        Assert.Throws<ArgumentNullException>(() => applier.Apply(null!, Nothing));
        Assert.Throws<ArgumentNullException>(() => applier.Apply(_closure.Session, null!));
    }

    private static CompilerDependencyStep Step { get; } =
        new(new(new(ExpansionFixtures.Assembly, 0x06000200)), CompilerDependencyKind.MethodDependency);

    private void Apply(ReachabilityInstructionAnalysis analysis) =>
        new ReachabilityInstructionApplier(_closure.World).Apply(_closure.Session, analysis);

    private static FieldInstanceModel Field(string name, EntityKey owner, CliTypeIdentity ownerType, int token) => new(
        new(new(ExpansionFixtures.Assembly, 0x04000000 + token), owner, name, CliValueKind.I4, false), ownerType,
        CliTypeIdentity.FromStackKind(CliValueKind.I4));
}
