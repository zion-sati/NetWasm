// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RemainingDefinitionTests : IDisposable
{
    private readonly LoadedFields _program = new("public class Plain { public static int Old; public static int Later() => 4; }");

    public void Dispose() => _program.Dispose();

    [Fact]
    public void WhatTheEditRemovedIsNamed()
    {
        var (field, method) = (_program.Field("Old").Key, _program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == "Later").Key);
        var services = _program.Services;
        var withoutMethod = new RemainingDefinitionsFactory().Create(services.Methods, services.Fields, Removed(method));
        var withoutField = new RemainingDefinitionsFactory().Create(services.Methods, services.Fields, Removed(field));

        Assert.Same(services.Fields.GetField(field), withoutMethod.Fields.GetField(field));
        Assert.Same(services.Methods.GetMethod(method), withoutField.Methods.GetMethod(method));
        Assert.Equal("Plain.Gone was removed, and the app still has it",
            Assert.Throws<RemovedDefinitionException>(() => withoutField.Fields.GetField(field)).Message);
        Assert.Equal("Plain.Gone was removed, and the app still has it",
            Assert.Throws<RemovedDefinitionException>(() => withoutMethod.Methods.GetMethod(method)).Message);
    }

    [Fact]
    public void WhatIsAskedForIsRecorded()
    {
        var (field, method) = (_program.Field("Old").Key, _program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == "Later").Key);
        var asked = new HashSet<EntityKey>();
        var recording = new RecordingDefinitionsFactory().Create(_program.Services.Methods, _program.Services.Fields, asked);
        Assert.Empty(asked);

        Assert.Same(_program.Services.Fields.GetField(field), recording.Fields.GetField(field));
        Assert.Same(_program.Services.Methods.GetMethod(method), recording.Methods.GetMethod(method));
        recording.Methods.GetMethod(method);

        Assert.Equal(new HashSet<EntityKey> { field, method }, asked);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (methods, fields) = (StageFixtures.Silent<IMethodRepository>(), StageFixtures.Silent<IFieldRepository>());

        Assert.Throws<ArgumentNullException>("inner", () => new RemainingMethodRepository(null!, Removed(default)));
        Assert.Throws<ArgumentNullException>("removed", () => new RemainingMethodRepository(methods, null!));
        Assert.Throws<ArgumentNullException>("inner", () => new RemainingFieldRepository(null!, Removed(default)));
        Assert.Throws<ArgumentNullException>("removed", () => new RemainingFieldRepository(fields, null!));
        Assert.Throws<ArgumentNullException>("inner", () => new RecordingMethodRepository(null!, new HashSet<EntityKey>()));
        Assert.Throws<ArgumentNullException>("asked", () => new RecordingMethodRepository(methods, null!));
        Assert.Throws<ArgumentNullException>("inner", () => new RecordingFieldRepository(null!, new HashSet<EntityKey>()));
        Assert.Throws<ArgumentNullException>("asked", () => new RecordingFieldRepository(fields, null!));
    }

    private static Dictionary<EntityKey, RemovedDefinition> Removed(EntityKey key) => new() { [key] = new(key.MetadataToken, "Gone", 0x02000002, "Plain") };
}
