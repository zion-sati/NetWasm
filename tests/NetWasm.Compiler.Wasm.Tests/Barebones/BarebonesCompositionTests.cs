// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

public sealed class BarebonesCompositionTests
{
    [Fact]
    public void ABarebonesModuleIsAssembledWithoutARuntime()
    {
        using var provider = Compose(static services => services.UseBarebonesModule());

        AssertBodies(provider);
        Assert.IsType<BarebonesModuleEmitter>(provider.GetRequiredService<IWasmModuleEmitter>());
        Assert.IsType<TrappingStaticInitializerFunctionEmitter>(provider.GetRequiredService<IStaticInitializerFunctionEmitter>());
        Assert.IsType<BarebonesCallbackBoundaryEmitter>(provider.GetRequiredService<INativeCallbackBoundaryEmitter>());
        Assert.IsType<BarebonesMemoryPlanner>(provider.GetRequiredService<IBarebonesMemoryPlanner>());
        Assert.IsType<StartFunctionAppender>(provider.GetRequiredService<IStartFunctionAppender>());
    }

    // A worker emits bodies only, for the module another container assembles.
    [Fact]
    public void AWorkerEmitsTheSameBodies()
    {
        using var provider = Compose(static services => services.UseBarebonesBodies());

        AssertBodies(provider);
        Assert.IsType<WasmModuleEmitter>(provider.GetRequiredService<IWasmModuleEmitter>());
    }

    // For a program with a throw or a catch, whose clean-ups run for exceptions.
    [Fact]
    public void AProgramWithExceptionsTagsItsThrowsAndCatchesThem()
    {
        using var provider = Compose(static services => services.UseBarebonesModule().UseBarebonesExceptions());

        AssertBodies(provider);
        Assert.IsType<BarebonesThrownRegionEmitter>(provider.GetRequiredService<IThrownRegionEmitter>());
        Assert.IsType<StackPointerRestoreEmitter>(provider.GetRequiredService<ILandingPadRestoreEmitter>());
        Assert.IsType<TaggedThrowEmitter>(provider.GetRequiredService<IThrowEmitter>());
        Assert.IsType<StoppingStaticConstructorCallEmitter>(provider.GetRequiredService<IStaticConstructorCallEmitter>());
        Assert.IsType<ThrowsAndCallsThrow>(provider.GetRequiredService<IProtectedCodeThrowClassifier>());
        Assert.IsType<HandlersThrowsAndCallsThrow>(provider.GetRequiredService<IHandlerThrowClassifier>());
    }

    [Fact]
    public void MissingServicesAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => { BarebonesServiceCollectionExtensions.UseBarebonesModule(null!); });
        Assert.Throws<ArgumentNullException>(() => { BarebonesServiceCollectionExtensions.UseBarebonesBodies(null!); });
        Assert.Throws<ArgumentNullException>(() => { BarebonesServiceCollectionExtensions.UseBarebonesExceptions(null!); });
    }

    private static void AssertBodies(ServiceProvider provider)
    {
        Assert.IsType<TrappingCheckEmitter>(provider.GetRequiredService<IImplicitExceptionEmitter>());
        Assert.IsType<BarebonesRuntimeImports>(provider.GetRequiredService<IRuntimeImportResolver>());
        Assert.IsType<NoCollectingImports>(provider.GetRequiredService<ICollectingRuntimeImportResolver>());
        Assert.IsType<BarebonesHostCallBoundaryEmitter>(provider.GetRequiredService<IHostCallBoundaryEmitter>());
        Assert.IsType<StackPointerFrameAllocator>(provider.GetRequiredService<IValueFrameAllocator>());
        Assert.IsType<StackPointerFrameReleaser>(provider.GetRequiredService<IValueFrameReleaser>());
        Assert.IsType<FixedStackBlockPlanner>(provider.GetRequiredService<IValueFrameLayoutPlanner>());
        Assert.IsType<UnmappedFrameReferencePlanner>(provider.GetRequiredService<IValueFrameReferenceMapPlanner>());
        Assert.IsType<RuntimeNeedDiagnosticFactory>(provider.GetRequiredService<IMethodDefectExceptionFactory>());
    }

    private static ServiceProvider Compose(Action<IServiceCollection> use)
    {
        var services = new ServiceCollection();
        EmitterTestSupport.AddWasmModuleEmission(services, new FakeProgram(), new FakeIntrinsics(), new RecordingLayoutProvider());
        use(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
