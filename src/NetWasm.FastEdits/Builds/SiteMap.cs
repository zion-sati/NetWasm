// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NetWasm.FastEdits.Builds;

/// <param name="Files">Where each file of the site is, by its address.</param>
internal sealed record SiteMap([property: JsonPropertyName("files")] IReadOnlyDictionary<string, string>? Files);
