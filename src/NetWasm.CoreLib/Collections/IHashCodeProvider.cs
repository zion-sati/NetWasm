// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Collections/IHashCodeProvider.cs

using System.Runtime.CompilerServices;

namespace System.Collections
{
    /// <summary>
    /// Provides a mechanism for a <see cref="Hashtable"/> user to override the default
    /// GetHashCode() function on Objects, providing their own hash function.
    /// </summary>
    [Obsolete("IHashCodeProvider has been deprecated. Use IEqualityComparer instead.")]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public interface IHashCodeProvider
    {
        /// <summary>Returns a hash code for the given object.</summary>
        int GetHashCode(object obj);
    }
}
