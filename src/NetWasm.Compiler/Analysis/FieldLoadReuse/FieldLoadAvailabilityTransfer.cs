// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class FieldLoadAvailabilityTransfer : IFieldLoadAvailabilityTransfer
{
    public FieldLoadAvailability Transfer(
        FieldLoadAvailability available, FieldLoadAvailability nothing, FieldLoadEffect effect, int? made)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (effect.Overwrites is { } overwrite)
        {
            available = available.Without(overwrite);
        }
        switch (effect)
        {
            case FieldLoadEffect.FieldStore store:
                available = available.WithoutSlotFieldsOf(store.Definition);
                break;
            case FieldLoadEffect.SlotStore store:
                available = available.WithoutFieldsOf(store.Slot);
                break;
            case FieldLoadEffect.StaticAccess access:
                // A type's first static access may run its initializer; once one of
                // its statics is known read, it has run.
                if (access.RunsInitializer && !available.HoldsStaticOf(access.DeclaringType))
                {
                    available = nothing;
                }
                if (access.Stored is { } stored)
                {
                    available = available.WithoutStaticsOf(stored);
                }
                break;
            case FieldLoadEffect.Everything:
                available = nothing;
                break;
        }
        return made is { } key ? available.With(key) : available;
    }
}
