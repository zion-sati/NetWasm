// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Pipeline.Reporters;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class SettledProgramReaderTests
{
    // A method the program holds by definition and as an instance too is read once; two instances of one definition are two
    // methods of it.
    [Fact]
    public void ReadsEachBodyTheCompileEmitsOnce()
    {
        var plain = Body(1, "Plain");
        var first = Body(2, "First");
        var second = Body(3, "Second");
        var program = Program([plain, first], [("Plain", plain), ("Second", second)]);

        var settled = new SettledProgramReader().Read(program);

        Assert.Equal(3, settled.Bodies.Count);
        Assert.Same(plain.Body, settled.Bodies[plain.Method.CanonicalName]);
        Assert.Same(second.Body, settled.Bodies[second.Method.CanonicalName]);
        Assert.Same(second.Method, Assert.Single(settled.Methods[SplittingFixtures.Key(3)]));
        Assert.Empty(settled.Methods[SplittingFixtures.Key(4)]);
    }

    [Fact]
    public void LeavesOutABodyAGenericRecursionWasCutOffAt()
    {
        var program = ReportedPrograms.Of(body => body with { GenericRecursion = new("Unit.Run0()", "cut") }, body => body);

        var settled = new SettledProgramReader().Read(program);

        Assert.Empty(settled.Methods[ReportedPrograms.Method(0).Key]);
        Assert.Single(settled.Methods[ReportedPrograms.Method(1).Key]);
        Assert.Single(settled.Bodies);
    }

    [Fact]
    public void NeedsAProgram() => Assert.Throws<ArgumentNullException>(() => new SettledProgramReader().Read(null!));

    private static ManagedMethodBody Body(int row, string name)
    {
        var method = SplittingFixtures.Method(row, name);
        return ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
            method, SplittingFixtures.Instance(method));
    }

    private static ReachableProgram Program(ManagedMethodBody[] methods, (string Name, ManagedMethodBody Body)[] constructed) =>
        ValidationTestData.Program() with
        {
            Methods = methods.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(),
            ConstructedMethods = constructed.ToImmutableDictionary(entry => entry.Name, entry => entry.Body).ToProgramDictionary(),
        };
}
