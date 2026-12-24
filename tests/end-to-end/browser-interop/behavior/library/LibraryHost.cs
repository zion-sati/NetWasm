// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices.JavaScript;

// Imports two functions the app imports too.
public static class LibraryHost
{
    [JSImport("describe", "behavior.host")] public static extern string Describe(int value);
    [JSImport("globalThis.Math.max")] public static extern int Max(int left, int right);
}
