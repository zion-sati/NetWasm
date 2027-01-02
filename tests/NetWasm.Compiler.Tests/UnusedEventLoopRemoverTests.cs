// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests;

public sealed class UnusedEventLoopRemoverTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly EntityKey Services = new(CoreLib, 0x02000010);
    private static readonly EntityKey Scheduler = new(CoreLib, 0x04000001);
    private static readonly EntityKey Other = new(CoreLib, 0x04000002);
    private static readonly EntityKey OfAnotherType = new(CoreLib, 0x04000003);
    private static readonly EntityKey OfAnotherNamespace = new(EmissionFixtures.App, 0x04000001);
    private static readonly ProgramExport Run = new("netwasm.events.run", new(CoreLib, 0x06000001));
    private static readonly ProgramExport Callback = new("netwasm.events.callback", new(CoreLib, 0x06000002));
    private static readonly ProgramExport Add = new("add", new(EmissionFixtures.App, 0x06000003));

    [Fact]
    public void AProgramThatNeverSchedulesWorkLosesOnlyTheLoop() =>
        Assert.Equal([Add], Remove(Program(Other), Run, Add, Callback).Exports);

    [Fact]
    public void AProgramThatSchedulesWorkKeepsTheLoop() =>
        Assert.Equal([Run, Add, Callback], Remove(Program(Scheduler), Run, Add, Callback).Exports);

    // Only the field of CoreLib's own type starts a loop, whatever else has a field of its name.
    [Fact]
    public void AProgramThatSetsOnlyOtherTypesFieldsOfThatNameLosesTheLoop()
    {
        Assert.Equal([Add], Remove(Program(OfAnotherType), Run, Add, Callback).Exports);
        Assert.Equal([Add], Remove(Program(OfAnotherNamespace), Run, Add, Callback).Exports);
    }

    // Such a program can be given code that schedules work after it is built.
    [Fact]
    public void AProgramWhoseWritesAreUnknownKeepsTheLoop() =>
        Assert.Equal([Run, Callback], Remove(ValidationTestData.Program(), Run, Callback).Exports);

    [Fact]
    public void AProgramWithoutTheLoopIsLeftAsItIs()
    {
        var program = Program(Other);
        var preparation = EmissionFixtures.Preparation(program, null, Add);
        var remover = new UnusedEventLoopRemover(EmissionFixtures.Fake<IFieldRepositoryFactory>((_, _) =>
            throw new InvalidOperationException("read the fields of a program without the loop")));

        Assert.Same(preparation, remover.Remove(preparation, EmissionFixtures.Snapshot, program));
    }

    [Fact]
    public void ACoreLibWithoutTheSchedulerFailsTheBuild()
    {
        var program = Program(Other);
        var preparation = EmissionFixtures.Preparation(program, null, Run);

        var missing = Assert.Throws<CompilerException>(() => Remover().Remove(preparation, EmissionFixtures.Snapshot, program));

        Assert.Equal(DiagnosticCode.RuntimeContract, missing.Diagnostic.Code);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var program = Program(Other);
        var preparation = EmissionFixtures.Preparation(program);

        Assert.Throws<ArgumentNullException>("fields", () => new UnusedEventLoopRemover(null!));
        Assert.Throws<ArgumentNullException>("preparation", () => Remover().Remove(null!, Snapshot(), program));
        Assert.Throws<ArgumentNullException>("metadata", () => Remover().Remove(preparation, null!, program));
        Assert.Throws<ArgumentNullException>("program", () => Remover().Remove(preparation, Snapshot(), null!));
    }

    private static CompilationPreparation Remove(ReachableProgram program, params ProgramExport[] exports) =>
        Remover().Remove(EmissionFixtures.Preparation(program, null, exports), Snapshot(), program);

    private static UnusedEventLoopRemover Remover()
    {
        var fields = EmissionFixtures.Fake<IFieldRepository>((_, arguments) => new FieldDefinitionModel((EntityKey)arguments[0]!, Services,
            Other.Equals(arguments[0]) ? "_scheduler" : "_commandScheduler", CliValueKind.ManagedReference, true));
        return new(EmissionFixtures.Fake<IFieldRepositoryFactory>((_, _) => fields));
    }

    private static ReachableProgram Program(EntityKey written) =>
        ValidationTestData.Program() with { FieldWrites = new([written], new([], [], [])) };

    private static MetadataCompilationSnapshot Snapshot() => new([], EmissionFixtures.App,
        [
            new TypeDefinitionModel(Services, "System.Runtime.InteropServices", "PlatformServices", false, [Other, Scheduler], []),
            new TypeDefinitionModel(new(CoreLib, 0x02000011), "System.Runtime.InteropServices", "Marshal", false, [OfAnotherType], []),
            new TypeDefinitionModel(new(EmissionFixtures.App, 0x02000001), "App", "PlatformServices", false, [OfAnotherNamespace], []),
        ], [], []);
}
