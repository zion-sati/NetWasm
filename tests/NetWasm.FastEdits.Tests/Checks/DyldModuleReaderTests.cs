// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using System.Text;
using NetWasm.FastEdits.Checks;

namespace NetWasm.FastEdits.Tests.Checks;

public sealed class DyldModuleReaderTests : IDisposable
{
    // The loader's own, and something else is there after the next call.
    private readonly nint _text = Marshal.AllocHGlobal(100);
    private int _readings;

    public void Dispose() => Marshal.FreeHGlobal(_text);

    // The list at each reading. The last one stays.
    private DyldModuleReader Reader(params string?[][] lists)
    {
        string?[] now = [];
        return new(
            () => (uint)(now = lists[Math.Min(_readings++, lists.Length - 1)]).Length,
            index =>
            {
                if (now[(int)index] is not { } name) return 0;
                Marshal.Copy(Encoding.UTF8.GetBytes(name + "\0"), 0, _text, Encoding.UTF8.GetByteCount(name) + 1);
                return _text;
            });
    }

    [Fact]
    public void NamesAllInTheirOrder()
    {
        Assert.Equal(["/dotnet", "/usr/lib/libSystem.B.dylib", "/pr\u00e9/a.dylib"], Reader(["/dotnet", "/usr/lib/libSystem.B.dylib", "/pr\u00e9/a.dylib"]).Read());
        Assert.Equal(2, _readings);
    }

    [Fact]
    public void AListThatChangedIsReadAgain()
    {
        // One was unloaded while the list was read, so that the last place had none; then as many are there, but others.
        Assert.Equal(["/dotnet", "/c"], Reader(["/dotnet", "/b", null], ["/dotnet", "/b"], ["/dotnet", "/c"]).Read());
        Assert.Equal(4, _readings);
    }

    [Fact]
    public void APlaceWithoutANameIsLeftOut() => Assert.Equal(["/dotnet", "/b"], Reader(["/dotnet", null, "/b"]).Read());

    [Fact]
    public void AListThatNeverStaysIsNone()
    {
        Assert.Empty(Reader([.. Enumerable.Range(0, 100).Select(static number => new[] { "/dotnet", $"/{number}" })]).Read());
        Assert.Equal(10, _readings);
    }

    [Fact]
    public void WithoutTheLoaderThereIsNone()
    {
        Assert.Empty(new DyldModuleReader(static () => throw new DllNotFoundException(), static _ => 0).Read());
        Assert.Empty(new DyldModuleReader(static () => 1, static _ => throw new EntryPointNotFoundException()).Read());
    }

    [Fact]
    public void NeedsBothFunctions()
    {
        Assert.Throws<ArgumentNullException>("count", () => new DyldModuleReader(null!, static _ => 0));
        Assert.Throws<ArgumentNullException>("name", () => new DyldModuleReader(static () => 0, null!));
    }
}
