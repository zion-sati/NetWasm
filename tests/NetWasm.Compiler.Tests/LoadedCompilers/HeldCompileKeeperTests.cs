// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class HeldCompileKeeperTests : IKeptCompileIdReader, IUnusedMemoryReleaser
{
    private static readonly HeldCompile Held = new(null!, new([], [], [], []), UnitFunctionIndices.Read([]));
    private readonly HeldCompileSlot _slot = new();
    private Guid? _kept;
    private int _reads, _releases;

    // Once for each: a compile that cannot be read is not read at every look.
    [Fact]
    public void ReadsEachKeptCompileOnce()
    {
        Read(() => Held);
        Assert.Equal((0, 0), (_reads, _releases));

        _kept = Guid.NewGuid();
        Read(() => Held);
        Assert.Same(Held, _slot.Compile);
        Read(() => Held);
        Assert.Equal((1, 1), (_reads, _releases));

        // Taken by a request that left the disk as it was.
        _slot.Compile = null;
        Read(() => Held);
        Assert.Null(_slot.Compile);

        _kept = Guid.NewGuid();
        _slot.Compile = Held;
        Read(() => null);
        Assert.Null(_slot.Compile);
        Assert.Equal((2, 2), (_reads, _releases));
    }

    // The page did not get the edit, so the next one follows the same compile again.
    [Fact]
    public void ACompileWhoseEditIsDroppedIsReadAgain()
    {
        _kept = Guid.NewGuid();
        Read(() => Held);
        _slot.Compile = null;
        var work = new WorkAfterAnswer();
        work.Steps.Enqueue(static () => { });

        new EditDropper(work, _slot).Drop();
        Read(() => Held);

        Assert.Empty(work.Steps);
        Assert.Same(Held, _slot.Compile);
        Assert.Equal(2, _reads);
        Assert.Throws<ArgumentNullException>("work", () => new EditDropper(null!, _slot));
        Assert.Throws<ArgumentNullException>("slot", () => new EditDropper(work, null!));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(BadImageFormatException))]
    public void AnAssemblyThatIsBeingWrittenLeavesNothingHeld(Type exception)
    {
        _kept = Guid.NewGuid();

        Read(() => throw (Exception)Activator.CreateInstance(exception)!);

        Assert.Null(_slot.Compile);
        Assert.Equal((1, 1), (_reads, _releases));
    }

    [Fact]
    public void SoDoesAProgramThatIsNotWhole()
    {
        _kept = Guid.NewGuid();
        Read(() => throw new CompilerException(new(DiagnosticCode.HostFailure, "error")));
        Assert.Null(_slot.Compile);

        // Any other error ends the process.
        _kept = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => Read(() => throw new InvalidOperationException()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("slot", () => new HeldCompileKeeper(null!, this, this));
        Assert.Throws<ArgumentNullException>("ids", () => new HeldCompileKeeper(_slot, null!, this));
        Assert.Throws<ArgumentNullException>("memory", () => new HeldCompileKeeper(_slot, this, null!));
        Assert.Throws<ArgumentNullException>("read", () => new HeldCompileKeeper(_slot, this, this).Hold("units", null!));
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddHeldCompiles());
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddHeldCompileReader(new()));
        Assert.Throws<ArgumentNullException>("slot", () => new ServiceCollection().AddHeldCompileReader(null!));
        new UnusedMemoryReleaser().Release();
    }

    Guid? IKeptCompileIdReader.Read(string location)
    {
        Assert.Equal("units", location);
        return _kept;
    }

    void IUnusedMemoryReleaser.Release() => _releases++;

    private void Read(Func<HeldCompile?> read) => new HeldCompileKeeper(_slot, this, this).Hold("units", () =>
    {
        _reads++;
        return read();
    });
}
