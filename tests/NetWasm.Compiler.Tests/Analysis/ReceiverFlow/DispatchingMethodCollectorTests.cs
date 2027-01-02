// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class DispatchingMethodCollectorTests
{
    private static readonly AssemblyIdentity Assembly = new("Dispatching");

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    // A call the receiver's type decides, of a method that is not virtual.
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    public void OnlyAFinalMethodsCallWaitsForNoReceivers(bool isVirtual, bool isFinal, bool depends) =>
        Assert.Equal(depends, new ReceiverDependentCallClassifier().DependsOnReceivers(Method(isVirtual, isFinal)));

    // A call named in a later round is still in the method's IL, which the inliner reads.
    [Fact]
    public void AMethodStaysOneWhenItsCallIsNamedLater()
    {
        var methods = new DispatchingMethodCollector(new ReceiverDependentCallClassifier());

        Assert.Equal(["First"], methods.Collect(Program(("First", Method(true, false)), ("Final", Method(true, true)))));
        Assert.Equal(["First", "Second"], methods.Collect(Program(("Second", Method(true, false)))).Order());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("calls", () => new DispatchingMethodCollector(null!));
        Assert.Throws<ArgumentNullException>("program", () => new DispatchingMethodCollector(new ReceiverDependentCallClassifier()).Collect(null!));
        Assert.Throws<ArgumentNullException>("declaration", () => new ReceiverDependentCallClassifier().DependsOnReceivers(null!));
    }

    private static ReachableProgram Program(params (string Caller, MethodInstanceModel Declaration)[] calls) =>
        ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed()) with
        {
            DispatchCallSites = calls.Select(static call => new DispatchCallSiteModel(call.Caller, 4, call.Declaration, []))
                .ToImmutableDictionary(static site => site.Key, StringComparer.Ordinal).ToProgramDictionary(),
        };

    private static MethodInstanceModel Method(bool isVirtual, bool isFinal)
    {
        var type = CliTypeIdentity.Named(Assembly, "Fixture", "Called", isValueType: false);
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        return new(new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Get", false, signature, 0x2050) { IsVirtual = isVirtual, IsFinal = isFinal },
            type, [], signature);
    }
}
