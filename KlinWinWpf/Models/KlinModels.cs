using System.Collections.Generic;

namespace KlinWin.Models;

public sealed class BloatAppItem
{
    public required string PackagePattern { get; init; }
    public required string DisplayName { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public bool RecommendedRemove { get; init; } = true;

    public bool IsInstalled { get; set; }
    public bool SelectedForRemoval { get; set; }
}

public sealed class PolicyItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string GroupTag { get; init; }
    public bool InBalancedPreset { get; init; } = true;
    public bool InOldPcPreset { get; init; } = true;

    public bool IsApplied { get; set; }
}

public sealed class ServiceItem
{
    public required string ServiceName { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required string RiskTag { get; init; } // "SEGURO" ou "OPCIONAL"
    public string DefaultStartType { get; init; } = "demand"; // "auto" ou "demand"
    public bool DisableInBalanced { get; init; } = true;
    public bool DisableInOldPc { get; init; } = true;

    public bool ExistsOnSystem { get; set; }
    public string CurrentState { get; set; } = "Desconhecido";
    public bool IsDisabled { get; set; }
}

public sealed class TechnicianPreset
{
    public string Name { get; set; } = "Meu Padrão Técnico";
    public List<string> RemoveAppPatterns { get; set; } = new();
    public List<string> EnabledPolicies { get; set; } = new();
    public List<string> DisabledServices { get; set; } = new();
    public bool DisableTelemetryTasks { get; set; } = true;
}

public sealed class SystemSnapshot
{
    public int ProcessCount { get; init; }
    public int RamUsedPercent { get; init; }
    public double RamUsedGb { get; init; }
    public double RamTotalGb { get; init; }
    public double DiskFreeGb { get; init; }
    public string WindowsVersionLabel { get; init; } = "Windows";
}
