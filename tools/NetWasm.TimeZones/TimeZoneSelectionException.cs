// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.TimeZones;

// A zone selection the project asks for that the zone data cannot satisfy: a deliberate failure whose message says all
// a user needs.
public sealed class TimeZoneSelectionException(string message) : ArgumentException(message);
