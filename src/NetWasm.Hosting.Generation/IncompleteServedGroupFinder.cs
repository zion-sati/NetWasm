// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Finds an interface the app serves whose objects only another interface uses, which the app leaves to the host.</summary>
public sealed class IncompleteServedGroupFinder : IUnsupportedHostFeatureFinder
{
    private readonly string _interface;
    private readonly string _user;

    public IncompleteServedGroupFinder(string interfaceName, string user)
    {
        ArgumentException.ThrowIfNullOrEmpty(interfaceName);
        ArgumentException.ThrowIfNullOrEmpty(user);
        _interface = interfaceName;
        _user = user;
    }

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.FindServed(_interface) is not null && request.FindServed(_user) is null
            ? $"an app that serves {_interface} has to serve {_user} too, which uses its objects"
            : null;
    }
}
