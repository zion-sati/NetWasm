// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class MemberExecutionObstacleFinderTests
{
    private static readonly MethodInstanceModel Virtual = Method(0x06000001, isVirtual: true), Direct = Method(0x06000002);
    private static readonly CliTypeIdentity Added = CliTypeIdentity.Named(App, "", "Added", false), Silent = CliTypeIdentity.Named(App, "", "Silent", false);

    [Theory]
    [InlineData("Added", true)]
    [InlineData("Silent", false)]
    public void ATypeThatAnswersAMemberOfATreeIsReported(string receiver, bool reported)
    {
        var found = new MemberExecutionObstacleFinder().Find(Running(Virtual, Direct), [CliTypeIdentity.Named(App, "", receiver, false)], ChangedOverrides.None, new Answers(), Services(isEnum: false));

        Assert.Equal(reported ? $"an expression tree can call {Virtual.CanonicalName}, which the edit gives {Added} an answer for" : null, found);
    }

    // As an enum does whose members the edit changed.
    [Fact]
    public void ATypeThatTheListHasAlreadyIsNone()
    {
        Assert.Null(new MemberExecutionObstacleFinder().Find(Listing([Added], Virtual), [Added], ChangedOverrides.None, new Answers(), Services(isEnum: false)));
        Assert.NotNull(new MemberExecutionObstacleFinder().Find(Listing([Silent], Virtual), [Added], ChangedOverrides.None, new Answers(), Services(isEnum: false)));
        Assert.NotNull(new MemberExecutionObstacleFinder().Find(Listing([Added], Virtual), [], new(new HashSet<string> { "M6000001" }, [Added]), new Answers(), Services(isEnum: false)));
    }

    // Only a member of a changed name.
    [Theory]
    [InlineData("M6000001", true)]
    [InlineData("Other", false)]
    public void AnOverrideOfAMemberOfATreeIsReported(string name, bool reported) =>
        Assert.Equal(reported, new MemberExecutionObstacleFinder().Find(Running(Virtual), [], new(new HashSet<string> { name }, [Added]), new Answers(), Services(isEnum: false)) is not null);

    // Its text is in a method that the list names, and that is written again.
    [Fact]
    public void AnEnumHasNoOverride() =>
        Assert.Null(new MemberExecutionObstacleFinder().Find(Listing([Added], Virtual), [Added], new(new HashSet<string> { "M6000001" }, [Added]), new Answers(), Services(isEnum: true)));

    [Fact]
    public void AProgramWhoseTreesCallNoVirtualMemberAsksNothing() =>
        Assert.Null(new MemberExecutionObstacleFinder().Find(Running(Direct), [Added], ChangedOverrides.None, StageFixtures.Silent<IAnsweredDeclarationFinder>(), Services(isEnum: false)));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new MemberExecutionObstacleFinder();

        Assert.Throws<ArgumentNullException>("plans", () => finder.Find(null!, [], ChangedOverrides.None, new Answers(), Services(isEnum: false)));
        Assert.Throws<ArgumentNullException>("overrides", () => finder.Find(Running(), [], null!, new Answers(), Services(isEnum: false)));
        Assert.Throws<ArgumentNullException>("answered", () => finder.Find(Running(), [], ChangedOverrides.None, null!, Services(isEnum: false)));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Running(), [], ChangedOverrides.None, new Answers(), null!));
    }

    private static UnitPlans Running(params MethodInstanceModel[] members) => Listing([], members);

    private static UnitPlans Listing(CliTypeIdentity[] listed, params MethodInstanceModel[] members)
    {
        var plans = Plans(Program());
        return plans with
        {
            Target = plans.Target with
            {
                MethodPlans = MethodPlanLookups.Of(InstructionModulePlans.None with
                {
                    MemberExecution = MemberExecutionPlan.Empty with
                    {
                        Methods = members.ToImmutableDictionary(static member => member.CanonicalName, member => new MemberMethodExecutionPlan(member, member, member == Virtual, [.. listed.Select(type => new DispatchTargetModel(type, member))]), StringComparer.Ordinal),
                    },
                }),
            },
        };
    }

    private static ProgramMetadataServices Services(bool isEnum) => EditedMethodFixtures.Metadata(definitions: new Definitions(isEnum));

    private sealed class Definitions(bool isEnum) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => new(new(App, 0x02000009), "", "Added", isEnum, [], []) { IsEnum = isEnum };
    }

    private sealed class Answers : IAnsweredDeclarationFinder
    {
        public ImmutableArray<AnsweredDeclaration> Find(IReadOnlyCollection<MethodInstanceModel> declarations, IReadOnlyCollection<CliTypeIdentity> types)
        {
            Assert.DoesNotContain(Direct, declarations);
            return types.Contains(Added) ? [.. declarations.Select(static declaration => new AnsweredDeclaration(declaration, [new(Added, declaration)]))] : [];
        }
    }
}
