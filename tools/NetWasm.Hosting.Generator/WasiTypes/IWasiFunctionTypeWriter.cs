// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Hosting.Generator.WasiTypes;

internal interface IWasiFunctionTypeWriter
{
    WasiFunctionType Write(WasiFunction function, WasiTypeScope scope);
}
