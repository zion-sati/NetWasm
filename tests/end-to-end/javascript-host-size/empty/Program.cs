// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices.JavaScript;

public static class Exports
{
    [JSExport("run")]
    public static int Run(int value) => value + 1;
}
