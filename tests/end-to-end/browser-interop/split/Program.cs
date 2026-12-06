// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;
using NetWasm.Splitting;

// The page's exports over the shared code (Slice.cs).
public static partial class SplitExports
{
    [JSExport]
    public static bool IsSplit() => LazyModule.IsSplit;

    [JSExport]
    public static int MainWork(int input) => Slice.MainWork(input);

    [JSExport]
    public static Task<string> OpenReports(int input) => Slice.OpenReports(input);

    [JSExport]
    public static Task<int> OpenEditor(string text) => Slice.OpenEditor(text);

    [JSExport]
    public static Task Preload(string piece) => LazyModule.PreloadAsync(piece);
}
