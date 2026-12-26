using System.ComponentModel;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record OpenShiftSettings
{
    [Description("Address of the cluster of this place, as 'oc whoami --show-server' shows it. pbar deploy refuses every other one")]
    public required string Server { get; init; }

    [Description("Project in OpenShift where the scripts of this place run")]
    public required string Project { get; init; }
}
