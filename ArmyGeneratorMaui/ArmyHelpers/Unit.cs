using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;

public class Unit : ICloneable, INotifyPropertyChanged
{
    private BigInteger availableCount = 3;

    public event PropertyChangedEventHandler? PropertyChanged;

    public BigInteger AvailableCount
    {
        get => availableCount;
        set
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Available count cannot be negative.");
            if (value == availableCount)
                return;

            availableCount = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AvailableCount)));
        }
    }

    public void IncreaseAvailableCount() => AvailableCount++;

    public void DecreaseAvailableCount()
    {
        if (AvailableCount > 0)
            AvailableCount--;
    }

    [Newtonsoft.Json.JsonProperty]
    public string? Name { get; internal set; }
    [Newtonsoft.Json.JsonProperty]
    public List<string>? LeadedUnits { get; internal set; }
    [Newtonsoft.Json.JsonProperty]
    public int Price { get; internal set; }

    public object Clone()
    {
        var unit = (Unit)MemberwiseClone();
        unit.PropertyChanged = null;
        unit.Name = Name;
        unit.Price = Price;
        unit.LeadedUnits = LeadedUnits;

        return unit;
    }

    internal void AddLeadedUnit(string value)
    {
        LeadedUnits ??= new List<string>();
        LeadedUnits.Add(value);
    }

    internal void SetName(string? value)
    {
        if (value.Substring(0, value.Length / 2) == value.Substring((value.Length / 2))) { value = value.Substring(0, value.Length / 2); }
        Name = value;
    }
}