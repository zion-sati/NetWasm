// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedModuleWriterTests
{
    private static readonly byte[] Module = [1, 2];

    [Fact]
    public void GivesThePatcherWhatTheEditChangesAndAdds()
    {
        var bodies = new Dictionary<int, byte[]> { [0] = [0, 11] };
        var (added, data) = (new AppendedModuleFunction([1], [2]), new DataSegment(8, [3]));
        var patcher = new Patcher([9]);

        Assert.Equal([9], new EditedModuleWriter(patcher).Write(Module, new(bodies, new([], [data])) { Appended = [added], CallTypes = [[4]] })!);
        Assert.Same(Module, patcher.Module);
        Assert.Same(bodies, patcher.Patched!.Bodies);
        Assert.Equal(added, Assert.Single(patcher.Patched.Functions));
        Assert.Equal([[4]], patcher.Patched.CallTypes);
        Assert.Equal(data, Assert.Single(patcher.Patched.Data));
    }

    [Fact]
    public void AModuleThatCannotBePatchedGivesNone() =>
        Assert.Null(new EditedModuleWriter(new Patcher(null)).Write(Module, new(new Dictionary<int, byte[]>(), new([], []))));

    [Fact]
    public void NeedsItsInputs()
    {
        var writer = new EditedModuleWriter(new Patcher(null));

        Assert.Throws<ArgumentNullException>("module", () => writer.Write(null!, new(new Dictionary<int, byte[]>(), new([], []))));
        Assert.Throws<ArgumentNullException>("patch", () => writer.Write(Module, null!));
        Assert.Throws<ArgumentNullException>("patcher", () => new EditedModuleWriter(null!));
    }

    private sealed class Patcher(byte[]? patched) : IModulePatcher
    {
        public byte[]? Module { get; private set; }

        public ModulePatch? Patched { get; private set; }

        public byte[]? Patch(byte[] application, ModulePatch patch)
        {
            (Module, Patched) = (application, patch);
            return patched;
        }
    }
}
