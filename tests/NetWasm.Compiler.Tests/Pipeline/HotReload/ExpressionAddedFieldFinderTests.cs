// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class ExpressionAddedFieldFinderTests
{
    private static readonly AssemblyIdentity App = new("App");

    [Fact]
    public void NamesTheFirstAddedFieldAnExpressionTreeUses()
    {
        Assert.Equal("the edit added the field Second, which an expression tree reads or writes",
            new ExpressionAddedFieldFinder().Find(CompilationInputs.Empty, Program(("First", false), ("Third", true), ("Second", true))));
        Assert.Null(new ExpressionAddedFieldFinder().Find(CompilationInputs.Empty, Program(("First", false))));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ExpressionAddedFieldFinder().Find(null!, StageFixtures.Program));
        Assert.Throws<ArgumentNullException>(() => new ExpressionAddedFieldFinder().Find(CompilationInputs.Empty, null!));
    }

    private static ReachableProgram Program(params (string Name, bool Added)[] fields) => StageFixtures.Program with
    {
        MemberExecution = MemberExecutionPlan.Empty with
        {
            Fields = fields.Select((field, index) => new FieldInstanceModel(
                new FieldDefinitionModel(new(App, 0x04000001 + index), new(App, 0x02000002), field.Name, CliTypeIdentity.FromStackKind(CliValueKind.I4), isStatic: false)
                {
                    IsBesideObject = field.Added,
                }, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), CliTypeIdentity.FromStackKind(CliValueKind.I4)))
                .ToImmutableDictionary(field => field.Definition.Name),
        },
    };
}
