// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class TypeFactsReachabilityExpanderTests
{
    private readonly ExpansionSession _closure = new();
    private readonly Planner _planner = new();

    [Theory]
    [InlineData("RequiresTypeFacts")]
    [InlineData("RequiresGenericArguments")]
    [InlineData("RequiresDeclaringTypes")]
    [InlineData("RequiresGenericDefinitions")]
    [InlineData("RequiresElementTypes")]
    [InlineData("RequiresTypeAttributes")]
    [InlineData("RequiresInterfaces")]
    [InlineData("RequiresNullableUnderlyingTypes")]
    public void AnyFactAboutTypesNeedsTheirClosure(string requirement)
    {
        typeof(ReachabilityLedger).GetProperty(requirement, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_closure.Ledger, true);

        Expand();

        Assert.True(_closure.Ledger.RequiresTypeFacts);
        Assert.Single(_planner.Grown);
    }

    [Fact]
    public void AProgramThatReadsNoFactsPlansNothing()
    {
        Expand();

        Assert.False(_closure.Ledger.RequiresTypeFacts);
        Assert.Empty(_planner.Grown);
    }

    // The closure starts from every type the program has, and what it requires can be seen at run time.
    [Fact]
    public void AddsWhatTheProgramsTypesRequire()
    {
        var (box, boxType) = _closure.World.Define("Test.Box");
        var (required, requiredType) = _closure.World.Define("Test.Base");
        var array = CliTypeIdentity.SzArray(boxType);
        _closure.Ledger.Types.Add(box);
        _closure.Ledger.ConstructedTypes.Add(array);
        _closure.Ledger.RequiresTypeFacts = true;
        _planner.Required = [requiredType];

        Expand();

        Assert.Equal([boxType, array], _planner.Seeds);
        Assert.Equal([requiredType], _closure.Ledger.RuntimeTypes);
        Assert.Empty(_closure.Ledger.TypeObjects);
        Assert.Contains(required, _closure.Ledger.Types);
    }

    // A pointer type is a generic argument or an element a query can return, and needs its identity only then.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void APointerTypeKeepsItsIdentityWhereAQueryCanReturnIt(bool arguments, bool elements, bool keeps)
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(_closure.World.Define("Test.Box").Identity);
        _closure.Ledger.RequiresTypeFacts = true;
        _closure.Ledger.RequiresGenericArguments = arguments;
        _closure.Ledger.RequiresElementTypes = elements;
        _planner.Required = [pointer];

        Expand();

        Assert.Equal(keeps, _closure.Ledger.ConstructedTypes.Contains(pointer));
    }

    // The closure planned so far grows until the program reads more facts.
    [Fact]
    public void AClosureIsPlannedAnewOnlyForOtherFacts()
    {
        _closure.Ledger.RequiresInterfaces = true;
        Expand();
        Expand();
        _closure.Ledger.RequiresElementTypes = true;
        Expand();

        Assert.Equal(3, _planner.Grown.Count);
        Assert.Same(_planner.Grown[0], _planner.Grown[1]);
        Assert.NotSame(_planner.Grown[1], _planner.Grown[2]);
        Assert.Equal(new RuntimeTypeFactReads(ElementTypes: true, Interfaces: true), _planner.Grown[2].Reads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VerificationRejectsAGrownClosureThatDiffersFromAFreshOne(bool same)
    {
        var type = _closure.World.Define("Test.Base").Identity;
        _closure.Ledger.RequiresTypeFacts = true;
        _planner.Required = [type];
        _planner.Fresh = same ? [type] : [];
        var expander = new TypeFactsReachabilityExpander(_planner, _closure.World, verifies: true);

        if (same) expander.Expand(_closure.Session);
        else Assert.Throws<InvalidOperationException>(() => expander.Expand(_closure.Session));

        Assert.Equal(same, _closure.Ledger.RuntimeTypes.Contains(type));
    }

    [Fact]
    public void RejectsAMissingSession() =>
        Assert.Throws<ArgumentNullException>(() => new TypeFactsReachabilityExpander(_planner, _closure.World).Expand(null!));

    private void Expand() => new TypeFactsReachabilityExpander(_planner, _closure.World).Expand(_closure.Session);

    private sealed class Planner : IRuntimeTypeFactsClosurePlanner
    {
        public ImmutableArray<CliTypeIdentity> Required { get; set; } = [];

        public ImmutableArray<CliTypeIdentity> Fresh { get; set; } = [];

        public ImmutableArray<CliTypeIdentity> Seeds { get; private set; } = [];

        public List<RuntimeTypeFactsClosure> Grown { get; } = [];

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactReads reads) => Fresh;

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactsClosure known)
        {
            Seeds = seeds;
            Grown.Add(known);
            known.Required.UnionWith(Required);
            return Required;
        }
    }
}
