// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// Which host imports a program's JavaScript boundaries call: the string length and copy of a string crossing, the
// release of a handle, and the release of a subscription.
internal sealed record InteropImportNeeds(bool Strings, bool Objects, bool Subscriptions);
