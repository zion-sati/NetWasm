// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

using static Constants.ConstantRewriteTestSupport;

public sealed class EvaluatedMethodRecordingTests
{
    private static readonly CilMethodBody Read = Body(Instruction(0, CilOperation.Return));

    // Also one whose body cannot be read, which an edit may make readable.
    [Fact]
    public void EveryMethodAskedForIsRecorded()
    {
        var ledger = new EvaluatedMethodLedger();
        var reader = new RecordingCalleeMethodBodyReader(new Bodies(), ledger);

        Assert.True(reader.TryReadMethodBody(Method(1), out var instance));
        Assert.Same(Read, instance);
        Assert.False(reader.TryReadMethodBody(Method(2), out _));
        Assert.True(reader.TryReadMethodBody(Method(3).Definition, out var definition));
        Assert.Same(Read, definition);
        Assert.True(reader.TryReadMethodBody(Method(1), out _));

        Assert.True(ledger.Methods.SetEquals([Method(1).Definition.Key, Method(2).Definition.Key, Method(3).Definition.Key]));
    }

    [Fact]
    public void TheProgramSaysWhatWasRecordedWhileItWasBuilt()
    {
        var ledger = new EvaluatedMethodLedger();
        var program = ValidationTestData.Program();
        var builder = new EvaluatedMethodRecordingClosureBuilder(EmissionFixtures.Fake<IReachabilityClosureBuilder>((_, _) =>
        {
            ledger.Add(Method(4).Definition.Key);
            return program;
        }), ledger);

        Assert.Equal([Method(4).Definition.Key], builder.Build(null, []).EvaluatedMethods);
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var ledger = new EvaluatedMethodLedger();
        var reader = new RecordingCalleeMethodBodyReader(new Bodies(), ledger);
        Assert.Throws<ArgumentNullException>("inner", () => new RecordingCalleeMethodBodyReader(null!, ledger));
        Assert.Throws<ArgumentNullException>("ledger", () => new RecordingCalleeMethodBodyReader(new Bodies(), null!));
        Assert.Throws<ArgumentNullException>("method", () => reader.TryReadMethodBody((MethodDefinitionModel)null!, out _));
        Assert.Throws<ArgumentNullException>("method", () => reader.TryReadMethodBody((MethodInstanceModel)null!, out _));
        Assert.Throws<ArgumentNullException>("inner", () => new EvaluatedMethodRecordingClosureBuilder(null!, ledger));
        Assert.Throws<ArgumentNullException>("ledger", () => new EvaluatedMethodRecordingClosureBuilder(EmissionFixtures.Fake<IReachabilityClosureBuilder>((_, _) => null), null!));
    }

    // Every method but the second has a body.
    private sealed class Bodies : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            (body = method.Key == Method(2).Definition.Key ? null : Read) is not null;

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            TryReadMethodBody(method.Definition, out body);
    }
}
