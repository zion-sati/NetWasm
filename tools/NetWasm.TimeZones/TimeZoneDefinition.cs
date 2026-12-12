// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;

namespace NetWasm.TimeZones;

// A zone's TZif file as tzdata ships it. An alias carries its target's file under its own name; zone.tab lists only
// canonical zones, as tzdata's does.
internal sealed record TimeZoneDefinition(
    string Name,
    ImmutableArray<byte> Tzif,
    bool IsAlias = false);
