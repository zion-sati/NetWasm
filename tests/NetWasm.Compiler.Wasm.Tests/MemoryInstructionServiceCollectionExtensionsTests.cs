// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;

namespace NetWasm.Compiler.Wasm.Tests;

// The call and dispatch emitters ask the registered classifier whether a call runs its type's initializer first. It
// answers precisely: a strict type without a .cctor has none to run, so its static method's call, or a delegate's
// dispatch to it, neither guards nor roots for one.
public sealed class MemoryInstructionServiceCollectionExtensionsTests
{
    private static readonly EntityKey Type = new(new AssemblyIdentity("Initialization"), 0x02000001);
    private static readonly MethodDefinitionModel Read = new(
        new EntityKey(Type.Assembly, 0x06000001), Type, "Read", true,
        MethodSignatureModel.Create(CliValueKind.Void), 1);
    private static readonly MethodDefinitionModel Cctor = Read with
    {
        Key = new EntityKey(Type.Assembly, 0x06000002),
        Name = ".cctor",
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegistersTheClassifierThatTriggersOnlyAnInitializerTheTypeDeclares(bool initializer)
    {
        var program = new Repositories(
            new(Type, "", "Owner", false, [], initializer ? [Read.Key, Cctor.Key] : [Read.Key]));
        using var services = new ServiceCollection()
            .AddSingleton<ITypeRepository>(program)
            .AddSingleton<IMethodRepository>(program)
            .AddWasmMemoryInstructions()
            .BuildServiceProvider();

        Assert.IsType<PreciseStaticConstructorClassifier>(
            services.GetRequiredService<IPreciseStaticConstructorClassifier>());
        Assert.Equal(initializer, services.GetRequiredService<IMethodInitializationTriggerClassifier>().Classify(Read));
    }

    private sealed class Repositories(TypeDefinitionModel type) : ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => type;

        public MethodDefinitionModel GetMethod(EntityKey key) => key == Cctor.Key ? Cctor : Read;
    }
}
