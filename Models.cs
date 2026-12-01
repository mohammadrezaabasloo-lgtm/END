namespace PMPaydar;

public sealed class Device
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string Location { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string Notes { get; set; } = "";
    public override string ToString() => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} - {Name}";
}

public sealed class ActivityDefinition
{
    public long Id { get; set; }
    public long DeviceId { get; set; }
    public string DeviceName { get; set; } = "";
    public string Title { get; set; } = "";
    public int IntervalDays { get; set; }
    public string Instructions { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class MaintenanceRecord
{
    public long Id { get; set; }
    public long DeviceId { get; set; }
    public long ActivityId { get; set; }
    public string DeviceName { get; set; } = "";
    public string ActivityName { get; set; } = "";
    public string DateIso { get; set; } = "";
    public string DatePersian => PersianDate.FromIso(DateIso);
    public string Technician { get; set; } = "";
    public string Description { get; set; } = "";
    public string Result { get; set; } = "";
}

public sealed class DueItem
{
    public long DeviceId { get; set; }
    public long ActivityId { get; set; }
    public string Device { get; set; } = "";
    public string Activity { get; set; } = "";
    public string LastService { get; set; } = "-";
    public string DueDate { get; set; } = "";
    public int DaysRemaining { get; set; }
    public string Status => DaysRemaining < 0 ? $"عقب‌افتاده ({-DaysRemaining} روز)" : DaysRemaining == 0 ? "موعد امروز" : $"{DaysRemaining} روز تا موعد";
}
