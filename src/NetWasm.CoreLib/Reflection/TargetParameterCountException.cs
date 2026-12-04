// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Reflection/TargetParameterCountException.cs
// NetWasm: formatter deserialization is not supported; the serialization constructor throws
// PlatformNotSupportedException, as the other exception types' do.

using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System.Reflection
{
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public sealed class TargetParameterCountException : ApplicationException
    {
        public TargetParameterCountException()
            : base(SR.Arg_TargetParameterCountException)
        {
            HResult = HResults.COR_E_TARGETPARAMCOUNT;
        }

        public TargetParameterCountException(string? message)
            : base(message ?? SR.Arg_TargetParameterCountException)
        {
            HResult = HResults.COR_E_TARGETPARAMCOUNT;
        }

        public TargetParameterCountException(string? message, Exception? inner)
            : base(message ?? SR.Arg_TargetParameterCountException, inner)
        {
            HResult = HResults.COR_E_TARGETPARAMCOUNT;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        private TargetParameterCountException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("TargetParameterCountException formatter deserialization is not available on this NetWasm platform.");
#else
        private TargetParameterCountException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
        }
#endif
    }
}
