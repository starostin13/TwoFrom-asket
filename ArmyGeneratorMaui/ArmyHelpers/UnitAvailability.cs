using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

internal sealed class UnitAvailability
{
    private readonly Dictionary<Unit, BigInteger> remaining;

    public UnitAvailability(IEnumerable<Unit> units)
    {
        remaining = units.Distinct().ToDictionary(unit => unit, unit => unit.AvailableCount);
    }

    public bool CanUse(Unit unit) => remaining.TryGetValue(unit, out var count) && count > 0;

    public bool CanUseTogether(Unit first, Unit second) =>
        CanUse(first) && CanUse(second) && (!ReferenceEquals(first, second) || remaining[first] > 1);

    public void Use(Unit unit)
    {
        if (!CanUse(unit))
            throw new InvalidOperationException("No copies of this unit are available.");
        remaining[unit]--;
    }
}
